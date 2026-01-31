using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Dynamic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Net.Http;
using System.Text;
using System.Text.RegularExpressions;
using Calculator;
using Crawler.Core;
using Crawler.Models.Shops;
using Domains;
using Domains.Enums;
using Domains.Models.Calculator;
using Domains.Models.Crawler;
using Domains.ViewModels;
using Domains.ViewModels.TapsiShop;
using GiliX.Common;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Newtonsoft.Json;
using PersianDate.Standard;
using Serilog;
using SnappShopAdmin.Enums;
using SnappShopAdmin.Models;
using SnappShopAdmin.Services;
using SnappShopAdmin.Services.Automation;
using VWare.SnappShop.Client;
using Application.Persistence;
using VWare.Calculator.Service.Base;
using VWare.Calculator.Service.Cache;
using VWare.Calculator.Service.Helper;
using VWare.Calculator.Service.Infrastructure.Qa;
using VWare.Calculator.Service.Infrastructure.Time;
using VWare.Calculator.Service.Mapper;
using Microsoft.Extensions.Configuration;
using PanelProductService = SnappShopAdmin.Services.ProductService;
using AutomationProductService = SnappShopAdmin.Services.Automation.ProductService;


namespace VWare.Calculator.Service.Infrastructure;

public class Core : BaseClass
{
    #region Fields and Variables
    private static readonly Serilog.ILogger _logger = Log.ForContext<Core>();
    private static readonly Serilog.ILogger _healthLogger = Log.ForContext("SourceContext", "CrawlerHealth");
    private static readonly HashSet<Domains.Enums.Shop> _supplierShops = Enum.GetValues<Domains.Enums.Shop>()
        .Where(s => s != Domains.Enums.Shop.SnappShop)
        .ToHashSet();
    private static readonly HashSet<Domains.Enums.Shop> _offlineManualShops = new()
    {
        Domains.Enums.Shop.OfflinePurchased,
        Domains.Enums.Shop.OfflineInput1,
        Domains.Enums.Shop.OfflineInput2
    };
    private static readonly (Domains.Enums.Shop Shop, string SellerName)[] _offlineManualSources =
    {
        (Domains.Enums.Shop.OfflinePurchased, "OfflinePurchased"),
        (Domains.Enums.Shop.OfflineInput1, "OfflineInput1"),
        (Domains.Enums.Shop.OfflineInput2, "OfflineInput2"),
    };
    private static readonly Regex WarrantyMonthsRegex = new(@"\d+", RegexOptions.Compiled);
    private const string ShopCacheKeySuffix = "|shop";

    private SettingsModel _settings;
    private readonly IOptionsMonitor<SettingsModel> _settingsMonitor;

    private readonly GoogleSheet _googleSheet;
    private readonly Price _price;
    private readonly CacheService _cache;
    private readonly Excel _excel;
    private readonly DbService _dbService;
    private readonly ISnappShopClient _snappShopClient;
    private readonly IAppClock _clock;
    private readonly CrawlerLauncher _crawlerLauncher;
    private readonly SuccessTracker _successTracker;
    private readonly SmartInventoryResetter _smartResetter;
    private readonly IConfiguration _configuration;
    private Dictionary<(Guid ProductId, string VariantKey), VWareProductVariant>? _runVariantCache;
    private readonly SnappShopOfferSnapshotWriter _snapshotWriter;
    #endregion

    private sealed class RunContext
    {
        public List<List<object>> FilteredValues { get; } = new();
        public List<ProductList_Data> ProductListData { get; } = new();
        public Dictionary<string, (string CategoryId, string? CategoryTitle)> PanelCategoryLookup { get; } = new(StringComparer.OrdinalIgnoreCase);
        public List<SnappShopProduct> SnappShopProducts { get; } = new();
    }

    public Core(
        IOptionsMonitor<SettingsModel> settingsMonitor,
        GoogleSheet googleSheet,
        Price price,
        CacheService cache,
        Excel excel,
        DbService dbService,
        ISnappShopClient snappShopClient,
        IAppClock clock,
        CrawlerLauncher crawlerLauncher,
        SuccessTracker successTracker,
        SmartInventoryResetter smartResetter,
        IConfiguration configuration)
    {
        _settingsMonitor = settingsMonitor ?? throw new ArgumentNullException(nameof(settingsMonitor));
        _settings = _settingsMonitor.CurrentValue ?? throw new InvalidOperationException("SettingsModel is not configured.");

        _googleSheet = googleSheet ?? throw new ArgumentNullException(nameof(googleSheet));
        _price = price ?? throw new ArgumentNullException(nameof(price));
        _cache = cache ?? throw new ArgumentNullException(nameof(cache));
        _excel = excel ?? throw new ArgumentNullException(nameof(excel));
        _dbService = dbService ?? throw new ArgumentNullException(nameof(dbService));
        _snappShopClient = snappShopClient ?? throw new ArgumentNullException(nameof(snappShopClient));
        _clock = clock ?? throw new ArgumentNullException(nameof(clock));
        _crawlerLauncher = crawlerLauncher ?? throw new ArgumentNullException(nameof(crawlerLauncher));
        _successTracker = successTracker ?? throw new ArgumentNullException(nameof(successTracker));
        _smartResetter = smartResetter ?? throw new ArgumentNullException(nameof(smartResetter));
        _configuration = configuration ?? throw new ArgumentNullException(nameof(configuration));

        _snapshotWriter = new SnappShopOfferSnapshotWriter(_dbService);
    }

    #region Main Methods
    public Task StartAsync()
    {
        return ExecuteCorePipelineAsync(runCrawler: false, runCalculator: true);
    }

    public Task RunSnappShopUpdateAsync()
    {
        return ExecuteCorePipelineAsync(runCrawler: false, runCalculator: true);
    }

    private async Task ExecuteCorePipelineAsync(bool runCrawler, bool runCalculator)
    {
        if (!runCrawler && !runCalculator)
        {
            return;
        }

        if (_settings == null)
        {
            _logger.Error("{Method}: Settings not found!", GetThis());
            return;
        }

        // Log run mode at startup
        if (_settings.IsQaMode)
        {
            _logger.Warning("{Method}: *** QA MODE ACTIVE *** SnappShop API calls are DISABLED. Results will be logged only.", GetThis());
            SnappShopApiGuard.SetMode(RunMode.QA);
        }
        else
        {
            _logger.Information("{Method}: Running in LIVE mode - SnappShop API updates ENABLED", GetThis());
            SnappShopApiGuard.SetMode(RunMode.Live);
        }

        // HOTFIX: Log color alias status
        if (Price.DisableColorAlias)
        {
            _logger.Warning("{Method}: ColorAlias matching is DISABLED (temporary hotfix)", GetThis());
        }

        // === FRESHNESS CHECK - AUTO-TRIGGER CRAWLER IF NEEDED ===
        var crawlerAutoTriggerEnabled = _configuration.GetValue<bool>("CrawlerAutoTrigger:Enabled", true);

        if (crawlerAutoTriggerEnabled)
        {
            var areFresh = await _crawlerLauncher.ArePricesFreshAsync();

            if (!areFresh)
            {
                _logger.Warning("{Method}: === PRICES ARE STALE === Triggering Crawler automatically...", GetThis());

                var launchResult = await _crawlerLauncher.LaunchCrawlerAndWaitAsync();

                if (!launchResult.IsSuccess)
                {
                    _logger.Error("{Method}: Crawler failed! {Error}", GetThis(), launchResult.ErrorMessage);
                    Console.WriteLine($"ERROR: Crawler failed - {launchResult.ErrorMessage}");

                    if (launchResult.IsTimeout)
                    {
                        Console.WriteLine("Consider increasing CrawlerAutoTrigger:TimeoutMinutes in appsettings.json");
                    }

                    return; // Abort - cannot calculate with stale prices
                }

                _logger.Information("{Method}: Crawler completed successfully. Proceeding with calculations.", GetThis());
            }
            else
            {
                _logger.Information("{Method}: Prices are fresh. Proceeding with calculations.", GetThis());
            }
        }
        // === END FRESHNESS CHECK ===

        await ReloadSettingsFromGoogleSheetAsync();

        var dataList = await LoadSourceDataAsync();
        if (dataList == null || dataList.Count == 0)
        {
            _logger.Warning("{Method}: No data loaded from Google Sheet or CSV. Aborting run.", GetThis());
            return;
        }

        var context = await BuildRunContextAsync(dataList);
        if (context == null)
        {
            return;
        }

        _logger.Warning("{Method}: filteredValues Count after filter: {Count}", GetThis(), context.FilteredValues.Count);

        if (context.FilteredValues.Count == 0)
        {
            return;
        }

        if (runCrawler)
        {
            _logger.Information(
                "{Method}: Crawling has moved to VWare.Crawler.Service; skipping local crawler pipeline.",
                GetThis());
        }

        if (runCalculator)
        {
            await RunCalculatorByTypeAsync(context);
        }
    }

    private async Task RunCalculatorByTypeAsync(RunContext context)
    {
        switch (_settings.Calculator.Type)
        {
            case CalculatorType.QaMode:
                await RunQaModeAsync(context.FilteredValues);
                break;

            case CalculatorType.QaModeWithCalculate:
                await RunQaModeWithCalculateAsync(context.FilteredValues);
                break;

            case CalculatorType.SnappShopBox:
                await RunBoxCalculatorAsync(context.FilteredValues);
                break;

            case CalculatorType.AllSite:
                await RunAllSiteAsync(context.FilteredValues);
                break;

            case CalculatorType.SnappShopAdmin:
                await RunSnappShopAdminAsync(context.FilteredValues, context.ProductListData, context.SnappShopProducts, context.PanelCategoryLookup);
                break;

            case CalculatorType.SnappShopFinal:
                await RunCalculatorAsync(context.FilteredValues);
                break;

            case CalculatorType.OnlyData:
            default:
                break;
        }
    }

    private async Task ReloadSettingsFromGoogleSheetAsync()
    {
        if (!_settings.UseGoogleSheetSettings)
        {
            return;
        }

        var excelList = await _googleSheet.GetGoogleSheetDataAsync(
            "Settings",
            "",
            _settings.Calculator.SnappShop.SpreadId);

        if (excelList != null)
        {
            var baseSettings = _settingsMonitor.CurrentValue ?? _settings;
            var sheetOverrides = GetExcelSettings(excelList);
            _settings = FinalSetting(baseSettings, sheetOverrides);
        }
    }

    private async Task<List<List<object>>?> LoadSourceDataAsync()
    {
        List<List<object>>? dataList = null;
        bool csvConfigured = _settings.GoogleSheet.UseCsv && !string.IsNullOrWhiteSpace(_settings.GoogleSheet.CsvPath);

        if (csvConfigured && !File.Exists(_settings.GoogleSheet.CsvPath))
        {
            _logger.Warning(
                "{Method}: CSV is enabled but file not found at {Path}. Falling back to Google Sheet.",
                GetThis(),
                _settings.GoogleSheet.CsvPath);
            csvConfigured = false;
        }

        if (csvConfigured)
        {
            _logger.Information(
                "{Method}: Loading data from CSV file. Path: {Path}",
                GetThis(),
                _settings.GoogleSheet.CsvPath);
            dataList = LoadValuesFromCsv(_settings.GoogleSheet.CsvPath);
        }
        else
        {
            _logger.Information(
                "{Method}: Loading data from Google Sheet. Sheet: {Sheet}, SpreadId: {SpreadId}",
                GetThis(),
                _settings.GoogleSheet.Name,
                _settings.GoogleSheet.SpreadId);

            dataList = await _googleSheet.GetGoogleSheetDataAsync(
                _settings.GoogleSheet.Name,
                _settings.GoogleSheet.ColumnRange,
                _settings.GoogleSheet.SpreadId);

            if ((dataList == null || dataList.Count == 0) &&
                !string.IsNullOrWhiteSpace(_settings.GoogleSheet.CsvPath) &&
                File.Exists(_settings.GoogleSheet.CsvPath))
            {
                _logger.Warning(
                    "{Method}: Google Sheet returned no data, falling back to CSV at {Path}.",
                    GetThis(),
                    _settings.GoogleSheet.CsvPath);

                dataList = LoadValuesFromCsv(_settings.GoogleSheet.CsvPath);
            }
        }

        return dataList;
    }

    private async Task<RunContext?> BuildRunContextAsync(List<List<object>> dataList)
    {
        if (dataList == null || dataList.Count == 0)
        {
            _logger.Warning("{Method}: No data loaded from Google Sheet or CSV. Aborting run.", GetThis());
            return null;
        }

        var statusIndex = _settings.GoogleSheet.ColumnIndex.Status;
        var snappShopIdIndex = _settings.GoogleSheet.ColumnIndex.SnappShopId;
        var snappShopLinkIndex = _settings.GoogleSheet.ColumnIndex.SnappShopLink;

        var context = new RunContext();

        if (_settings.Calculator.Type == CalculatorType.SnappShopAdmin)
        {
            var productLinkSet = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            var productListData = new List<ProductList_Data>();

            if (!_settings.Calculator.SnappShop.UseTokenApi)
            {
                var token = await GetSnappShopPanelTokenAsync();
                var shopCode = _settings.Calculator.SnappShop.ShopCode;
                SnappShopAdmin.Services.ProductService productService = new();

                Dictionary<string, string> categories = new()
                {
                    { "Mobile", "AqZkDJ" },
                    { "WearableGadget", "5Db1Lq" }
                };

                foreach (var categoryId in categories.Values)
                {
                    var pList = await productService.ProductListAsync(token, shopCode, 1, categoryId: categoryId);
                    if (pList.IsSuccess && pList.Value.Data != null)
                    {
                        productListData.AddRange(pList.Value.Data!);
                        AddPanelCategoriesToLookup(context.PanelCategoryLookup, pList.Value.Data!, categoryId);

                        var totalPages = pList.Value.Meta.Pagination.TotalPages ?? 1;
                        if (totalPages > 1)
                        {
                            for (int i = 2; i <= totalPages; i++)
                            {
                                pList = await productService.ProductListAsync(token, shopCode, i, categoryId: categoryId);
                                if (pList.IsSuccess && pList.Value.Data != null)
                                {
                                    productListData.AddRange(pList.Value.Data!);
                                    AddPanelCategoriesToLookup(context.PanelCategoryLookup, pList.Value.Data!, categoryId);
                                }
                                else
                                {
                                    var msg = "ProductList not found!!!";
                                    foreach (var err in pList.Errors)
                                        msg += ", " + err;
                                    _logger.Error("{Method}: {Message}", GetThis(), msg);
                                }
                            }
                        }
                    }
                    else
                    {
                        var msg = "ProductList not found!!!";
                        foreach (var err in pList.Errors)
                            msg += ", " + err;
                        _logger.Error("{Method}: {Message}", GetThis(), msg);
                    }
                }
            }

            List<SnappShopProduct> snappShopProducts = new();
            ApplicationDbContext? dbContext = null;
            try
            {
                dbContext = _dbService.DbContext();
                snappShopProducts = dbContext.SnappShopProducts
                    .Where(q => q.IsActive)
                    .ToList();

                _logger.Warning("{Method}: SnappShopProducts Count: {Count}", GetThis(), snappShopProducts.Count);

                if (snappShopProducts.Any())
                {
                    foreach (var product in snappShopProducts)
                    {
                        if (!string.IsNullOrWhiteSpace(product.Link))
                        {
                            var normalized = NormalizeSnappShopLink(product.Link!);
                            if (!string.IsNullOrEmpty(normalized))
                            {
                                productLinkSet.Add(normalized);
                            }
                        }
                    }
                }

                _logger.Warning("{Method}: productLinkList Count (normalized): {Count}", GetThis(), productLinkSet.Count);

                context.SnappShopProducts.AddRange(snappShopProducts);
            }
            catch (Exception ex)
            {
                var msg = $"Error in {GetThis()} : {GetAllErrorMessages(ex)}";
                Console.WriteLine(msg);
                _logger.Error("{Method}: {Message}", GetThis(), msg);
            }
            finally
            {
                dbContext?.Dispose();
            }

            context.ProductListData.AddRange(productListData);

            // Debug: Log header row with indices to verify column mapping
            var headerRow = dataList.FirstOrDefault();
            if (headerRow != null && headerRow.Count > 0)
            {
                _logger.Warning("{Method}: === HEADER ROW MAPPING (0-based index -> header text) ===", GetThis());
                for (int i = 0; i < headerRow.Count; i++)
                {
                    var headerText = headerRow[i]?.ToString() ?? "(empty)";
                    // Only log if header contains relevant keywords
                    if (headerText.ToLower().Contains("status") ||
                        headerText.ToLower().Contains("link") ||
                        headerText.ToLower().Contains("snapp") ||
                        headerText.ToLower().Contains("id") ||
                        i == statusIndex ||
                        i == snappShopLinkIndex ||
                        i == snappShopIdIndex)
                    {
                        _logger.Warning("{Method}: Index {Index} -> '{Header}'", GetThis(), i, headerText);
                    }
                }
                _logger.Warning("{Method}: === END HEADER MAPPING ===", GetThis());
            }

            // Debug: Log sample data from Google Sheet
            var allRows = dataList.Skip(1).ToList();
            _logger.Warning("{Method}: Total rows in Google Sheet (excluding header): {Count}", GetThis(), allRows.Count);
            _logger.Warning("{Method}: Config indices - StatusIndex={StatusIdx}, SnappShopIdIndex={IdIdx}, SnappShopLinkIndex={LinkIdx}",
                GetThis(), statusIndex, snappShopIdIndex, snappShopLinkIndex);

            if (allRows.Any())
            {
                var sampleRow = allRows.First();
                _logger.Warning("{Method}: Sample row columns count: {Count}", GetThis(), sampleRow.Count);

                // Log what we're actually reading at each configured index
                if (sampleRow.Count > statusIndex)
                {
                    var statusVal = sampleRow[statusIndex]?.ToString() ?? "(null)";
                    var headerAtStatusIdx = headerRow != null && headerRow.Count > statusIndex ? headerRow[statusIndex]?.ToString() : "(no header)";
                    _logger.Warning("{Method}: StatusIndex[{Col}] header='{Header}' value='{Value}'", GetThis(), statusIndex, headerAtStatusIdx, statusVal);
                }
                if (sampleRow.Count > snappShopLinkIndex)
                {
                    var linkVal = sampleRow[snappShopLinkIndex]?.ToString() ?? "(null)";
                    var headerAtLinkIdx = headerRow != null && headerRow.Count > snappShopLinkIndex ? headerRow[snappShopLinkIndex]?.ToString() : "(no header)";
                    _logger.Warning("{Method}: SnappShopLinkIndex[{Col}] header='{Header}' value='{Value}'", GetThis(), snappShopLinkIndex, headerAtLinkIdx, linkVal);
                }
                if (sampleRow.Count > snappShopIdIndex)
                {
                    var idVal = sampleRow[snappShopIdIndex]?.ToString() ?? "(null)";
                    var headerAtIdIdx = headerRow != null && headerRow.Count > snappShopIdIndex ? headerRow[snappShopIdIndex]?.ToString() : "(no header)";
                    _logger.Warning("{Method}: SnappShopIdIndex[{Col}] header='{Header}' value='{Value}'", GetThis(), snappShopIdIndex, headerAtIdIdx, idVal);
                }

                // Validation: Check if the configured indices make sense
                if (headerRow != null)
                {
                    var headerAtStatus = headerRow.Count > statusIndex ? headerRow[statusIndex]?.ToString()?.ToLower() ?? "" : "";
                    var headerAtLink = headerRow.Count > snappShopLinkIndex ? headerRow[snappShopLinkIndex]?.ToString()?.ToLower() ?? "" : "";

                    if (!headerAtStatus.Contains("status"))
                    {
                        _logger.Error("{Method}: INVALID_COLUMN_MAPPING - StatusIndex[{Col}] header='{Header}' does not contain 'status'. Expected a status column!",
                            GetThis(), statusIndex, headerRow.Count > statusIndex ? headerRow[statusIndex]?.ToString() : "(out of range)");
                    }
                    if (!headerAtLink.Contains("link"))
                    {
                        _logger.Error("{Method}: INVALID_COLUMN_MAPPING - SnappShopLinkIndex[{Col}] header='{Header}' does not contain 'link'. Expected a link column!",
                            GetThis(), snappShopLinkIndex, headerRow.Count > snappShopLinkIndex ? headerRow[snappShopLinkIndex]?.ToString() : "(out of range)");
                    }
                }

                // Count rows with "ok" status
                var okRows = allRows.Where(q => q.Count > statusIndex && q[statusIndex]?.ToString()?.Trim().ToLower() == "ok").ToList();
                _logger.Warning("{Method}: Rows with 'ok' status: {Count}", GetThis(), okRows.Count);

                // Count rows with non-empty SnappShopLink
                var linkRows = allRows.Where(q => q.Count > snappShopLinkIndex && !string.IsNullOrWhiteSpace(q[snappShopLinkIndex]?.ToString())).ToList();
                _logger.Warning("{Method}: Rows with SnappShopLink: {Count}", GetThis(), linkRows.Count);

                // If 0 ok rows found but there are rows, this is likely an index mismatch - help diagnose
                if (okRows.Count == 0 && allRows.Count > 0)
                {
                    _logger.Error("{Method}: ZERO_OK_ROWS_DETECTED - No rows have 'ok' status at index {StatusIdx}. Checking for 'ok' values in other columns...",
                        GetThis(), statusIndex);
                    // Scan first row for 'ok' value to help identify correct status column
                    for (int i = 0; i < sampleRow.Count; i++)
                    {
                        var val = sampleRow[i]?.ToString()?.Trim().ToLower();
                        if (val == "ok" || val == "disabled" || val == "pending")
                        {
                            var hdr = headerRow != null && headerRow.Count > i ? headerRow[i]?.ToString() : "(no header)";
                            _logger.Warning("{Method}: Found status-like value '{Value}' at index {Index} (header='{Header}'). Consider updating StatusIndex to {Index}.",
                                GetThis(), val, i, hdr, i);
                        }
                    }
                }
            }

            var rows = dataList
                .Skip(1)
                .Where(q =>
                    q != null &&
                    q.Count > Math.Max(snappShopLinkIndex, statusIndex) &&
                    !string.IsNullOrWhiteSpace(q[snappShopLinkIndex]?.ToString()) &&
                    q[statusIndex]?.ToString()?.Trim().ToLower() == "ok");

            if (!_settings.Calculator.SnappShop.UseTokenApi)
            {
                context.FilteredValues.AddRange(rows
                    .Where(q =>
                    {
                        var normalized = NormalizeSnappShopLink(q[snappShopLinkIndex]?.ToString());
                        return !string.IsNullOrEmpty(normalized) && productLinkSet.Contains(normalized);
                    })
                    .ToList());
            }
            else
            {
                context.FilteredValues.AddRange(rows.ToList());
            }
        }
        else
        {
            context.FilteredValues.AddRange(dataList
                .Skip(1)
                .Where(q =>
                    q != null &&
                    q.Count > Math.Max(snappShopIdIndex, statusIndex) &&
                    !string.IsNullOrWhiteSpace(q[snappShopIdIndex]?.ToString()) &&
                    !q[snappShopIdIndex]!.ToString()!.ToLower().Contains("#n/a") &&
                    q[statusIndex]?.ToString()?.Trim().ToLower() == "ok")
                .ToList());
        }

        return context;
    }

    public async Task<bool> FillingCacheAsync(List<List<object>> filteredValues)
    {
        _cache.ClearAll();
        bool result = false;

        var stopwatch = System.Diagnostics.Stopwatch.StartNew();
        var startedAtTehran = _clock.TehranNow;

        Console.WriteLine();
        Console.WriteLine($"Start of Finding All Data at {_clock.FormatTehran(startedAtTehran, "yyyy-MM-dd HH:mm:ss")}");
        Console.WriteLine();

        async Task<bool> CompleteAndReturnAsync(bool value)
        {
            stopwatch.Stop();
            var endedAtTehran = _clock.TehranNow;

            string cacheFile = $"cache_{_clock.FormatTehran(endedAtTehran, "yyyy-MM-dd_HH-mm-ss")}.json";
            _cache.SaveCacheToFile(cacheFile);

            _logger.Warning(
                "End of Finding All Data at {Timestamp} (Duration: {Duration})",
                _clock.FormatTehran(endedAtTehran, "yyyy-MM-dd HH:mm:ss"),
                stopwatch.Elapsed);

            Console.WriteLine();
            Console.WriteLine($"End of Finding All Data at {_clock.FormatTehran(endedAtTehran, "yyyy-MM-dd HH:mm:ss")} (Duration: {stopwatch.Elapsed})");
            Console.WriteLine();

            return value;
        }

        try
        {
            foreach (Domains.Enums.Shop shop in Enum.GetValues<Domains.Enums.Shop>().OrderByDescending(s => (int)s))
            {
                Console.WriteLine();
                Console.WriteLine("Start Shop: " + shop);
                Console.WriteLine();
                if (IsOfflineManualShop(shop))
                {
                    _logger.Information("{Method}: Skipping offline manual shop during crawling stage: {Shop}", GetThis(), shop);
                    continue;
                }

                if (!ShopMappings(_settings).TryGetValue(shop, out var mapping))
                    continue;

                ShopCreator? shopCreator = mapping.Creator;
                int columnLinkIndex = mapping.LinkColumn;

                if (shopCreator == null || !shopCreator.IsActive)
                    continue;

                var safeRows = filteredValues
                    .Where(row => row != null && row.Count > columnLinkIndex)
                    .ToList();

                if (safeRows.Count == 0)
                {
                    _logger.Warning(
                        "{Method}: No valid rows with column index {Index} for shop {Shop}. Skipping.",
                        GetThis(), columnLinkIndex, shop);

                    continue;
                }

                List<object> links = safeRows
                    .Select(row => row[columnLinkIndex])
                    .Where(v => v != null && !string.IsNullOrWhiteSpace(v.ToString()))
                    .Distinct()
                    .ToList();

                if (links.Count == 0)
                {
                    _logger.Information(
                        "{Method}: No links found for shop {Shop} in column {Index}.",
                        GetThis(), shop, columnLinkIndex);

                    continue;
                }

                await ShopFillCacheAsync(shop, shopCreator, links);
            }

            var allDataList = _cache.GetAll<List<ProductShopViewModel>>();
            if (allDataList == null || allDataList.Count == 0)
            {
                _logger.Warning("{Method}: Cache is empty after crawling. Skip DB sync.", GetThis());
                return await CompleteAndReturnAsync(false);
            }

            var nonEmptyLists = allDataList
                .Where(list => list != null && list.Count > 0)
                .ToList();

            if (nonEmptyLists.Count == 0)
            {
                _logger.Warning("{Method}: All cache entries were null/empty. Skip DB sync.", GetThis());
                return await CompleteAndReturnAsync(false);
            }

            var dbContext = _dbService.DbContext();
            var nowTehran = _clock.TehranNow;

            dbContext.Crawlers
                .Where(current => current.IsActive)
                .ExecuteUpdate(setters => setters.SetProperty(property => property.IsActive, false));

            Domains.Crawler crawler = new()
            {
                IsActive = true,
                IsSystemic = true,
                Title = _clock.FormatTehran(nowTehran, "yyyy-MM-dd HH:mm:ss")
            };
            dbContext.Crawlers.Add(crawler);

            foreach (var allData in nonEmptyLists)
            {
                foreach (var data in allData.Where(item => item != null))
                {
                    Domains.Product product = new()
                    {
                        Brand = data!.Brand,
                        Category = data.Category,
                        Color = data.Color ?? string.Empty,
                        DeliveryType = data.DeliveryType,
                        EnName = data.EnName,
                        Name = data.Name ?? string.Empty,
                        IsInBox = data.IsInBox,
                        Link = data.Link ?? string.Empty,
                        Price = data.Price,
                        PriceDiscountPercent = data.PriceDiscountPercent,
                        PriceWithDiscount = data.PriceWithDiscount,
                        PriceUnit = data.PriceUnit,
                        Seller = data.Seller ?? string.Empty,
                        SellerLink = data.SellerLink,
                        Warranty = data.Warranty,
                        IsSystemic = true,
                        Crawler = crawler
                    };

                    dbContext.Products.Add(product);
                }
            }

            await SaveChangesHandlingVariantConflictsAsync(dbContext);
            result = true;
        }
        catch (Exception ex)
        {
            var msg = ex.Message;
            if (ex.InnerException != null && !string.IsNullOrEmpty(ex.InnerException.Message))
                msg += $", Inner: {ex.InnerException.Message}";

            _logger.Error("{Method}: {Message}", GetThis(), msg);
            result = false;
        }

        return await CompleteAndReturnAsync(result);
    }

    private async Task<bool> ShopFillCacheAsync(Domains.Enums.Shop shop, ShopCreator shopCreator, List<object> links)
    {
        bool result = false;
        try
        {
            int totalTasks = links.Count;
            int batchSize = shopCreator.Options != null
                ? shopCreator.Options.BatchSizeForRunTasks
                : _settings.Calculator.BatchSizeForRunTasks;

            var stopwatch = System.Diagnostics.Stopwatch.StartNew();
            var shopName = shopCreator.Name;

            var lastValues = links
                .Where(q => q != null && !string.IsNullOrEmpty(q.ToString()!.Replace("-", "").Replace("_", "").Trim()))
                .ToList();

            for (int i = 0; i < lastValues.Count; i += batchSize)
            {
                var tasks = new List<Task>();
                var linkBatchList = lastValues.Skip(i).Take(batchSize).ToList();
                if (linkBatchList != null && linkBatchList.Count > 0)
                {
                    foreach (var link in linkBatchList)
                    {
                        if (link == null)
                        {
                            continue;
                        }

                        var rawUrl = link.ToString()!.Trim();
                        if (string.IsNullOrEmpty(rawUrl))
                        {
                            continue;
                        }

                        var url = shop == Domains.Enums.Shop.Zitro
                            ? rawUrl
                            : rawUrl.UrlCorrection();
                        if (!string.IsNullOrWhiteSpace(url))
                        {
                            var shopCacheKey = GetShopCacheKey(url);
                            _cache.Set(shopCacheKey, shop, DateTimeOffset.UtcNow.AddHours(2));
                        }

                        tasks.Add(Task.Run(() => _price.GetAllShopDataAsync(shopCreator, url)));
                    }
                    if (tasks.Count > 0)
                    {
                        await Task.WhenAll(tasks);
                    }
                }
            }

            result = true;

            stopwatch.Stop();
            _logger.Warning("Crawling ({Count} links) on {Shop} (Method: {Method}) (Duration: {Duration})",
                totalTasks, shopName, shopCreator.Options!.Method, stopwatch.Elapsed);
        }
        catch (Exception ex)
        {
            var msg = ex.Message;
            if (ex.InnerException != null && !string.IsNullOrEmpty(ex.InnerException.Message))
                msg += $", Inner: {ex.InnerException.Message}";

            _logger.Error("{Method}: {Message}", GetThis(), msg);
            result = false;
        }

        return result;
    }

    private async Task UpsertOfflineManualSuppliersAsync(ApplicationDbContext dbContext, Domains.Crawler crawler, List<object> row)
    {
        var linkIndex = _settings.GoogleSheet.ColumnIndex.SnappShopLink;
        var colorIndex = _settings.GoogleSheet.ColumnIndex.SnappShopColor;
        var warrantyIndex = _settings.GoogleSheet.ColumnIndex.SnappShopWarranty;
        var productNameIndex = _settings.GoogleSheet.ColumnIndex.SnappShopProductName;

        var rawLink = row.ElementAtOrDefault(linkIndex)?.ToString()?.Trim();
        var normalizedLink = rawLink?.UrlCorrection();
        if (string.IsNullOrWhiteSpace(normalizedLink))
        {
            return;
        }

        var color = row.ElementAtOrDefault(colorIndex)?.ToString()?.Trim();
        if (string.IsNullOrWhiteSpace(color))
        {
            return;
        }

        var warrantyText = row.ElementAtOrDefault(warrantyIndex)?.ToString();
        var productName = row.ElementAtOrDefault(productNameIndex)?.ToString()?.Trim();
        if (string.IsNullOrWhiteSpace(productName))
        {
            productName = normalizedLink;
        }

        bool hasChanges = false;

        foreach (var src in _offlineManualSources)
        {
            var cell = src.Shop switch
            {
                Domains.Enums.Shop.OfflinePurchased => row.ElementAtOrDefault(_settings.GoogleSheet.ColumnIndex.PurchasedPrice),
                Domains.Enums.Shop.OfflineInput1 => row.ElementAtOrDefault(_settings.GoogleSheet.ColumnIndex.OfflineInput1),
                Domains.Enums.Shop.OfflineInput2 => row.ElementAtOrDefault(_settings.GoogleSheet.ColumnIndex.OfflineInput2),
                _ => null
            };

            var txt = cell?.ToString()?.Replace(",", "").Trim();
            // Find any existing offline/manual supplier product regardless of CrawlerId
            var existing = await dbContext.Products.FirstOrDefaultAsync(p =>
                p.Link == normalizedLink &&
                p.Color == color &&
                p.Seller == src.SellerName);

            if (string.IsNullOrWhiteSpace(txt) || !decimal.TryParse(txt, out var price) || price <= 0)
            {
                if (existing != null)
                {
                    dbContext.Products.Remove(existing);
                    hasChanges = true;
                    _logger.Information(
                        "{Method}: Removed offline supplier price because cell was empty/invalid. Link={Link}, Color={Color}, Supplier={Supplier}",
                        GetThis(),
                        normalizedLink,
                        color,
                        src.SellerName);
                }

                continue;
            }

            var priceLong = (long)Math.Round(price);

            if (existing != null)
            {
                existing.Price = priceLong;
                existing.PriceWithDiscount = priceLong;
                existing.PriceDiscountPercent = 0;
                existing.IsInBox = true;
                existing.Warranty = warrantyText;
                // Ensure offline/manual supplier rows are not attributed to an active crawler run
                existing.CrawlerId = null;
                existing.Name = string.IsNullOrWhiteSpace(existing.Name) ? productName : existing.Name;
                existing.EnName ??= productName;
            }
            else
            {
                Domains.Product product = new()
                {
                    Brand = null,
                    Category = null,
                    Color = color,
                    DeliveryType = null,
                    EnName = productName,
                    Name = productName,
                    IsInBox = true,
                    Link = normalizedLink,
                    Price = priceLong,
                    PriceDiscountPercent = 0,
                    PriceWithDiscount = priceLong,
                    PriceUnit = null,
                    Seller = src.SellerName,
                    SellerLink = null,
                    Warranty = warrantyText,
                    IsSystemic = true,
                    // Offline/manual supplier rows should not be tied to the active crawler id
                    CrawlerId = null,
                };
                dbContext.Products.Add(product);
            }

            hasChanges = true;
            _logger.Information(
                "{Method}: Upserted offline supplier price. Link={Link}, Color={Color}, Supplier={Supplier}, BuyPrice={Price}",
                GetThis(),
                normalizedLink,
                color,
                src.SellerName,
                priceLong);
        }

            if (hasChanges)
            {
                await SaveChangesHandlingVariantConflictsAsync(dbContext);
            }
    }

    private async Task<bool> SaveDataToDbAsync()
    {
        bool result = false;
        var nowTehran = _clock.TehranNow;

        var dbContext = _dbService.DbContext();
        try
        {
            var allDataList = _cache.GetAll<List<ProductShopViewModel>>();
            if (allDataList != null && allDataList.Count > 0)
            {
                dbContext.Crawlers
                    .Where(current => current.IsActive == true)
                    .ExecuteUpdate(setters => setters.SetProperty(property => property.IsActive, false));

                Domains.Crawler crawler = new()
                {
                    IsActive = true,
                    IsSystemic = true,
                    Title = _clock.FormatTehran(nowTehran, "yyyy-MM-dd HH:mm:ss")
                };
                dbContext.Crawlers.Add(crawler);

                foreach (var allData in allDataList)
                {
                    foreach (var data in allData)
                    {
                    Domains.Product product = new()
                    {
                        Brand = data.Brand,
                        Category = data.Category,
                        Color = data.Color,
                        DeliveryType = data.DeliveryType,
                        EnName = data.EnName,
                        Name = data.Name,
                        IsInBox = data.IsInBox,
                        Link = data.Link,
                        Price = data.Price,
                        PriceDiscountPercent = data.PriceDiscountPercent,
                        PriceWithDiscount = data.PriceWithDiscount,
                        PriceUnit = data.PriceUnit,
                        Seller = data.Seller,
                        SellerLink = data.SellerLink,
                        Warranty = data.Warranty,
                        IsSystemic = true,
                        CrawlerId = crawler.Id,
                    };
                    dbContext.Products.Add(product);

                    var normalizedProductLink = data.Link?.UrlCorrection();
                    var variant = await ResolveOrCreateVariantAsync(
                        dbContext,
                        _settings.VendorKey,
                        data.Name,
                        data.Brand,
                        data.Category,
                        data.Color,
                        data.Warranty);

                    if (variant != null && !string.IsNullOrWhiteSpace(normalizedProductLink))
                    {
                        var shopForLink = GetShopFromCache(normalizedProductLink);
                        var offerShop = shopForLink ?? Domains.Enums.Shop.SnappShop;
                        if (shopForLink == null)
                        {
                            _logger.Warning(
                                "{Method}: No cached shop found for link {Link}; defaulting SupplierOffer.Shop to SnappShop.",
                                GetThis(),
                                normalizedProductLink);
                        }

                        var offer = new SupplierOffer
                        {
                            VendorKey = NormalizeVendorKeyForStorage(_settings.VendorKey),
                            VWareProductVariantId = variant.Id,
                            Shop = offerShop,
                            Seller = data.Seller?.Trim(),
                            Link = normalizedProductLink,
                            ColorRaw = data.Color,
                            WarrantyRaw = data.Warranty,
                            Price = data.Price,
                            PriceWithDiscount = data.PriceWithDiscount > 0 ? data.PriceWithDiscount : null,
                            CanGetBox = data.IsInBox,
                            IsInBox = data.IsInBox,
                            CrawlerRunId = crawler.Id
                        };

                        dbContext.SupplierOffers.Add(offer);
                        _logger.Information(
                            "{Method}: SupplierOffer persisted. Shop={Shop}, Link={Link}, Price={Price}", 
                            GetThis(),
                            offer.Shop,
                            offer.Link,
                            offer.Price);
                    }
                    }
                }

                await SaveChangesHandlingVariantConflictsAsync(dbContext);
            }

            result = true;
        }
        catch (Exception ex)
        {
            var msg = ex.Message;
            if (ex.InnerException != null && !string.IsNullOrEmpty(ex.InnerException.Message))
                msg += $", Inner: {ex.InnerException.Message}";

            _logger.Error("{Method}: {Message}", GetThis(), msg);
            result = false;
        }
        finally
        {
            _runVariantCache = null;
            dbContext.Dispose();
        }
        return result;
    }
    #endregion

    #region Methods – CSV

    private static List<string> ParseCsvLine(string line)
    {
        var values = new List<string>();
        if (string.IsNullOrEmpty(line))
            return values;

        var sb = new StringBuilder();
        bool inQuotes = false;

        for (int i = 0; i < line.Length; i++)
        {
            char c = line[i];

            if (c == '"')
            {
                if (inQuotes && i + 1 < line.Length && line[i + 1] == '"')
                {
                    // "" => "
                    sb.Append('"');
                    i++;
                }
                else
                {
                    inQuotes = !inQuotes;
                }
            }
            else if (c == ',' && !inQuotes)
            {
                values.Add(sb.ToString());
                sb.Clear();
            }
            else
            {
                sb.Append(c);
            }
        }

        values.Add(sb.ToString());
        return values;
    }

    private List<List<object>> LoadValuesFromCsv(string path)
    {
        var result = new List<List<object>>();

        try
        {
            if (string.IsNullOrWhiteSpace(path))
            {
                _logger.Error("{Method}: CsvPath is null or empty.", GetThis());
                return result;
            }

            if (!File.Exists(path))
            {
                _logger.Error("{Method}: CSV file not found at path: {Path}", GetThis(), path);
                return result;
            }

            using var reader = new StreamReader(path, Encoding.UTF8);
            string? line;
            while ((line = reader.ReadLine()) != null)
            {
                if (string.IsNullOrWhiteSpace(line))
                    continue;

                var columns = ParseCsvLine(line);
                var row = columns.Cast<object>().ToList();
                result.Add(row);
            }

            _logger.Information(
                "{Method}: Loaded {RowCount} rows from CSV file: {Path}",
                GetThis(),
                result.Count,
                path);
        }
        catch (Exception ex)
        {
            var msg = ex.Message;
            if (ex.InnerException != null && !string.IsNullOrEmpty(ex.InnerException.Message))
                msg += $", Inner: {ex.InnerException.Message}";

            _logger.Error("{Method}: Error while reading CSV. {Message}", GetThis(), msg);
        }

        return result;
    }
    #endregion

    #region Calculator / Excel / QA

    private async Task<bool> RunQaModeAsync(List<List<object>> filteredValues)
    {
        return await RunCalculatorAsync(filteredValues);
    }

    private async Task<bool> RunQaModeWithCalculateAsync(List<List<object>> filteredValues)
    {
        return await RunCalculatorAsync(filteredValues);
    }

    private async Task<bool> RunBoxCalculatorAsync(List<List<object>> filteredValues)
    {
        return await RunCalculatorAsync(filteredValues);
    }

    private async Task<bool> RunAllSiteAsync(List<List<object>> filteredValues)
    {
        return await RunCalculatorAsync(filteredValues);
    }

    private async Task<bool> RunSnappShopAdminAsync(
        List<List<object>> filteredValues,
        List<ProductList_Data> productListData,
        List<SnappShopProduct> snappShopProducts,
        Dictionary<string, (string CategoryId, string? CategoryTitle)>? panelCategoryLookup)
    {
        // reuse main calculator pipeline for SnappShopAdmin
        return await RunCalculatorAsync(filteredValues, productListData, snappShopProducts, panelCategoryLookup);
    }

    private async Task<bool> RunCalculatorAsync(
        List<List<object>> filteredValues,
        List<ProductList_Data>? productListData = null,
        List<SnappShopProduct>? snappShopProducts = null,
        Dictionary<string, (string CategoryId, string? CategoryTitle)>? panelCategoryLookup = null)
    {
        var stopwatch = System.Diagnostics.Stopwatch.StartNew();
        var startedAtTehran = _clock.TehranNow;
        bool result = false;

        var snappShopLinkIndex = _settings.GoogleSheet.ColumnIndex.SnappShopLink;
        var snappShopColorIndex = _settings.GoogleSheet.ColumnIndex.SnappShopColor;
        var snappShopIdIndex = _settings.GoogleSheet.ColumnIndex.SnappShopId;

        using var dbContext = _dbService.DbContext();
        _runVariantCache = new Dictionary<(Guid ProductId, string VariantKey), VWareProductVariant>();
        var crawler = await dbContext.Crawlers
            .AsNoTracking()
            .FirstOrDefaultAsync(q => q.IsActive, System.Threading.CancellationToken.None);

        if (crawler == null)
        {
            _logger.Error("{Method}: No active crawler found in DB.", GetThis());
            return false;
        }

        // Create a CrawlerRun for this Calculator execution (required for SnappShopOfferSnapshots FK)
        var crawlerRun = new CrawlerRun
        {
            Source = "Calculator",
            Shop = Domains.Enums.Shop.SnappShop,
            Status = Domains.Enums.CrawlerRunStatus.Running,
            StartedAtUtc = DateTime.UtcNow,
            TotalPages = filteredValues.Count
        };
        dbContext.CrawlerRuns.Add(crawlerRun);
        await dbContext.SaveChangesAsync();

        snappShopProducts ??= dbContext.SnappShopProducts
            .Where(q => q.IsActive)
            .ToList();
        snappShopProducts ??= new List<SnappShopProduct>();

        panelCategoryLookup ??= new Dictionary<string, (string CategoryId, string? CategoryTitle)>(StringComparer.OrdinalIgnoreCase);
        var panelProductsByLink = BuildPanelProductLookup(productListData);
        var pendingCategoryUpdates = new Dictionary<string, (string? CategoryId, string? CategoryTitle)>();
        var vendorKeyForRun = NormalizeVendorKeyForStorage(_settings.VendorKey);
        var persistedSupplierOffers = new Dictionary<string, SupplierOffer>();

        var healthRecord = new CrawlerHealthRecord
        {
            RunAt = DateTime.UtcNow,
            Provider = "SnappShopPricing",
            TotalUrls = filteredValues.Count
        };
        double totalDurationMs = 0;

        Domains.PriceUpdate priceUpdate = new()
        {
            Commission = _settings.Calculator.SnappShop.Commission,
            CrawlerId = crawler.Id,
            MaximumProfitPercentage = _settings.Calculator.MaximumProfitPercentage,
            MinimumProfitPercentage = _settings.Calculator.MinimumProfitPercentage,
            DeliveryCost = _settings.Calculator.SnappShop.DeliveryCost,
            DiscountPercentage = _settings.Calculator.DiscountPercentage,
            PriceBalanceUnit = _settings.Calculator.SnappShop.PriceBalanceUnit ?? 0,
            IsSystemic = true,
        };

        await dbContext.PriceUpdate.AddAsync(priceUpdate);

        int indx = 1;
        int indxUpdate = 0;
        var ProductsUpdateList = new List<ProductAutomationLUpdate_Product>();

        // Skip reason counters for diagnostics
        int skipNoPriceList = 0, skipEmptyLink = 0, skipNoSupplierPrices = 0;
        int skipNoEngine = 0, skipNoProductBox = 0, skipFloorPriceHigh = 0;
        int skipZeroPrice = 0, skipNoSnappProduct = 0, successCount = 0;
        var successRecords = new List<SuccessRecord>();
        var shopCode = _settings.Calculator.SnappShop.ShopCode;

        // QA Mode: Collect results for Google Sheets export
        var qaRows = new List<CalculatorQaRow>();
        var qaCounters = new QaRunCounters();
        string token = "";
        var panelToken = await GetSnappShopPanelTokenAsync();

        try
        {
            List<SnappShopExcelModel> excelList = new();
            var fetchedSnapshotUrls = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

            // === SMART INVENTORY RESET ===
            var smartResetEnabled = _configuration.GetValue<bool>("SmartInventoryReset:Enabled", true);

            if (!_settings.IsQaMode && _settings.Calculator.SnappShop.ResetStockBeforeRun)
            {
                if (smartResetEnabled)
                {
                    _logger.Warning("{Method}: === SMART INVENTORY RESET ===", GetThis());

                    var isFirstRun = await _successTracker.IsFirstRunAsync();

                    if (isFirstRun)
                    {
                        _logger.Warning("{Method}: First run detected - performing FULL inventory reset", GetThis());
                        Console.WriteLine("=== FIRST RUN: Full inventory reset ===");

                        var alsoDisable = _settings.Calculator.SnappShop.ResetAlsoDisable;
                        var (resetOk, resetCount, disabledCount) = await ResetSnappShopInventoryAsync(alsoDisable);

                        if (!resetOk)
                        {
                            _logger.Error("{Method}: Failed to reset inventory! Aborting.", GetThis());
                            Console.WriteLine("ERROR: Failed to reset inventory!");
                            return false;
                        }

                        _logger.Warning("{Method}: Full reset complete: {Count} products", GetThis(), resetCount);
                        Console.WriteLine($"Full reset complete: {resetCount} products");
                    }
                    else
                    {
                        _logger.Information("{Method}: Incremental reset will happen AFTER calculations.", GetThis());
                        Console.WriteLine("Incremental reset mode - will reset only products that lose prices after calculations");
                    }

                    _logger.Warning("{Method}: === END SMART INVENTORY RESET SETUP ===", GetThis());
                }
                else
                {
                    // Original full reset logic
                    _logger.Warning("{Method}: === INVENTORY RESET PHASE (FULL) ===", GetThis());
                    _logger.Warning("{Method}: Resetting all product inventory to 0...", GetThis());
                    Console.WriteLine("Resetting all product inventory to 0...");

                    var alsoDisable = _settings.Calculator.SnappShop.ResetAlsoDisable;
                    var (resetOk, resetCount, disabledCount) = await ResetSnappShopInventoryAsync(alsoDisable);

                    if (resetOk)
                    {
                        _logger.Warning("{Method}: Successfully reset inventory for {Count} products (disabled: {DisabledCount})",
                            GetThis(), resetCount, disabledCount);
                        Console.WriteLine($"Reset inventory for {resetCount} products (disabled: {disabledCount})");
                    }
                    else
                    {
                        _logger.Error("{Method}: Failed to reset inventory! Aborting to prevent stale data.", GetThis());
                        Console.WriteLine("ERROR: Failed to reset inventory!");
                        return false;
                    }

                    _logger.Warning("{Method}: === END INVENTORY RESET ===", GetThis());
                }
            }
            else if (_settings.IsQaMode)
            {
                _logger.Warning("{Method}: QA MODE - Skipping inventory reset", GetThis());
                Console.WriteLine("QA MODE: Skipping inventory reset");
            }
            else
            {
                _logger.Warning("{Method}: Inventory reset is DISABLED (ResetStockBeforeRun=false)", GetThis());
            }
            // === END SMART INVENTORY RESET ===

            foreach (var data in filteredValues)
            {
                var rowWatch = Stopwatch.StartNew();
                try
                {
                    await UpsertOfflineManualSuppliersAsync(dbContext, crawler, data);

                    var productCode = data.ElementAtOrDefault(snappShopIdIndex)?.ToString()?.Trim();

                    // Get supplier prices from VWareCrawlerDB (SupplierOfferPrices table)
                    Dictionary<Domains.Enums.Shop, PriceModel?>? priceList =
                        await _price.GetPriceListFromCrawlerDBAsync(data);
                    if (priceList == null)
                    {
                        skipNoPriceList++;
                        continue;
                    }

                    var lastMarketPrice = await GetLastMarketPriceAsync(dbContext, productCode);

                    var supplierOffers = priceList
                        .Where(kv => IsSupplierShop(kv.Key) && kv.Value != null && kv.Value.BuyPrice > 0)
                        .Select(kv => new SupplierPriceItem
                        {
                            ProductId = kv.Value!.ProductId,
                            ProductCode = productCode ?? string.Empty,
                            CrawlerId = crawler.Id,
                            Seller = kv.Value!.ProductSeller ?? string.Empty,
                            Shop = kv.Key,
                            SupplierPrice = kv.Value!.BuyPrice,
                            InsertDateTime = null
                        })
                        .ToList();

                    var filterResult = SupplierPriceOutlierFilter.Filter(
                        supplierOffers,
                        lastMarketPrice);

                    var filteredShops = filterResult.FilteredOffers
                        .Select(o => o.Shop)
                        .ToHashSet();

                    var supplierCandidates = BuildSupplierCandidates(priceList, filteredShops, crawler.Id);

                    foreach (var shopKey in priceList.Keys.Where(IsSupplierShop).ToList())
                    {
                        if (!filteredShops.Contains(shopKey))
                        {
                            priceList[shopKey] = null;
                        }
                    }

                    if (filterResult.RemovedOffers.Count > 0)
                    {
                        foreach (var removed in filterResult.RemovedOffers)
                        {
                            _logger.Warning(
                                "{Method}: Removed supplier price outlier. ProductCode={ProductCode}, Seller={Seller}, Price={Price}, Baseline={Baseline}, LastMarketPrice={LastMarketPrice}, Shop={Shop}",
                                GetThis(),
                                removed.ProductCode,
                                removed.Seller,
                                removed.SupplierPrice,
                                filterResult.BaselinePrice,
                                lastMarketPrice,
                                removed.Shop);
                        }
                    }

                    if (filterResult.UsedFallback)
                    {
                        _logger.Warning(
                            "{Method}: Outlier filter fallback: all supplier prices were excluded; using original prices for ProductCode={ProductCode}.",
                            GetThis(),
                            productCode ?? string.Empty);
                    }

                    ExtraPriceModel? extraPrice = null;
                    var chargerPriceObj = data[_settings.GoogleSheet.ColumnIndex.ChargerPrice];
                    if (chargerPriceObj != null && !string.IsNullOrWhiteSpace(chargerPriceObj.ToString()))
                    {
                        long cPrice = 0;
                        long.TryParse(chargerPriceObj.ToString()!.Replace(",", "").Trim(), out cPrice);
                        if (cPrice > 0)
                        {
                            extraPrice = new ExtraPriceModel { ChargerPrice = cPrice };
                        }
                    }

                    // Call snapshot writer as early as possible per crawled URL
                    var link = data[snappShopLinkIndex].ToString()!.Trim().UrlCorrection();
                    if (link.IsNullOrEmpty())
                    {
                        skipEmptyLink++;
                        continue;
                    }

                    var normalizedLink = NormalizeSnappShopLink(link)?.Replace("?nip", "", StringComparison.OrdinalIgnoreCase) ?? string.Empty;

                    // Fetch raw API model and persist snapshots (with caching and rate limiting)
                    // Controlled by EnableSnapshotFetch setting - disabled by default to avoid rate limiting
                    if (_settings.Calculator.EnableSnapshotFetch &&
                        !fetchedSnapshotUrls.Contains(normalizedLink) &&
                        !string.IsNullOrWhiteSpace(normalizedLink))
                    {
                        fetchedSnapshotUrls.Add(normalizedLink);
                        try
                        {
                            // Rate limit: delay between API calls to avoid 429 (500ms base)
                            await Task.Delay(500);
                            var model = await FetchSnappShopModelAsync(link);
                            if (model != null)
                            {
                                await _snapshotWriter.WriteSnapshotsAsync(crawlerRun.Id, normalizedLink, model, System.Threading.CancellationToken.None);
                            }
                        }
                        catch (Exception ex)
                        {
                            _logger.Warning("{Method}: Snapshot write failed for {Link}: {Message}", GetThis(), normalizedLink, ex.Message);
                        }
                    }

                    var color = data[snappShopColorIndex].ToString()!.Trim();

                    panelProductsByLink.TryGetValue(normalizedLink, out var panelProduct);

                    // FIX RC2: Pass productCode (SnappShop ID from sheet) as primary lookup key
                    var matchedSnappProduct = FindSnappShopProduct(link, color, snappShopProducts, productCode);

                    // Debug: log match result
                    if (matchedSnappProduct == null)
                    {
                        var productNum = ExtractProductNumberFromLink(normalizedLink);
                        _logger.Warning("{Method}: FindSnappShopProduct returned null for Link={Link}, Color={Color}, ProductNumber={ProductNum}, SnappShopId={SnappShopId}, SnappShopProductsCount={Count}",
                            GetThis(), normalizedLink, color, productNum, productCode, snappShopProducts.Count);
                    }

                    var categoryInfo = DetermineCategory(matchedSnappProduct, panelProduct, normalizedLink, panelCategoryLookup);
                    var categoryProfile = ResolveCategoryProfile(categoryInfo.CategoryId, categoryInfo.CategoryTitle, NormalizeCategoryKey(categoryInfo.CategoryId ?? categoryInfo.CategoryTitle));

                    if (matchedSnappProduct != null && (!string.IsNullOrWhiteSpace(categoryInfo.CategoryId) || !string.IsNullOrWhiteSpace(categoryInfo.CategoryTitle)))
                    {
                        var needsUpdate = false;
                        if (string.IsNullOrWhiteSpace(matchedSnappProduct.CategoryId) && !string.IsNullOrWhiteSpace(categoryInfo.CategoryId))
                        {
                            matchedSnappProduct.CategoryId = categoryInfo.CategoryId;
                            needsUpdate = true;
                        }

                        if (string.IsNullOrWhiteSpace(matchedSnappProduct.CategoryTitle) && !string.IsNullOrWhiteSpace(categoryInfo.CategoryTitle))
                        {
                            matchedSnappProduct.CategoryTitle = categoryInfo.CategoryTitle;
                            needsUpdate = true;
                        }

                        if (needsUpdate)
                        {
                            pendingCategoryUpdates[matchedSnappProduct.UniqId] = (matchedSnappProduct.CategoryId, matchedSnappProduct.CategoryTitle);
                        }
                    }

                    decimal? buyPriceOverride = null;
                    var supplierPrices = priceList
                        .Where(kv => IsSupplierShop(kv.Key) && kv.Value != null && kv.Value.BuyPrice > 0)
                        .Select(kv => (decimal)kv.Value!.BuyPrice)
                        .ToList();
                    if (supplierPrices.Any())
                    {
                        buyPriceOverride = supplierPrices.Min();
                        _logger.Information("{Method}: BuyPrice detected: {BuyPrice}", GetThis(), buyPriceOverride);
                    }
                    else
                    {
                        _logger.Information("{Method}: No supplier price available. Skipping SKU. Link={Link}, Color={Color}", GetThis(), link, color);
                        healthRecord.NoSupplierPrice++;
                        skipNoSupplierPrices++;
                        continue;
                    }

                    EnginePriceModel? enginePric = new Engine()
                        .CalculateSnappShopPrice(priceList, _settings, extraPrice, categoryProfile, buyPriceOverride);

                    if (enginePric == null)
                    {
                        healthRecord.NoStock++;
                        skipNoEngine++;
                        continue;
                    }

                    List<Domains.Product> productListForBox = dbContext.Products
                        .Where(q => q.Link == link && q.CrawlerId == crawler.Id)
                        .ToList();

                    var productBox = productListForBox?
                        .FirstOrDefault(q =>
                            q.IsInBox &&
                            string.Equals(q.Color?.Trim(), color?.Trim(), StringComparison.OrdinalIgnoreCase) &&
                            q.Seller.Trim() != _settings.ViravinNameInSnappShop);

                    // ==== FIX RC1: NoProductBox fallback to FloorPrice ====
                    bool useFloorPriceFallback = false;

                    if (productBox == null)
                    {
                        skipNoProductBox++;

                        if (_settings.Calculator.SnappShop.OnlyBoxMode)
                        {
                            // OnlyBoxMode=true: Must have BuyBox to proceed - skip
                            _logger.Information("{Method}: OnlyBoxMode: No BuyBox price found. Skipping SKU. Link={Link}, Color={Color}", GetThis(), link, color);
                            healthRecord.NoStock++;
                            continue;
                        }

                        // FloorPriceOnly fallback: BuyPrice exists but BuyBox missing
                        // Business requirement: Still update SnappShop with floor price
                        useFloorPriceFallback = true;
                        _logger.Information(
                            "{Method}: FloorPriceOnly mode: BuyBox missing, using floor price. Link={Link}, Color={Color}, BuyPrice={BuyPrice}, FloorPrice={FloorPrice}",
                            GetThis(), link, color,
                            buyPriceOverride, enginePric.FloorPrice);
                    }

                    // Handle nullable productBox for FloorPriceOnly fallback
                    var productBoxPrice = productBox?.PriceWithDiscount > 0
                        ? productBox.PriceWithDiscount
                        : productBox?.Price ?? 0;

                    decimal priceGetBox = 0;

                    #region Price Balance
                    if (_settings.Calculator.SnappShop.PriceBalanceUnit != null)
                    {
                        decimal priceBalanceUnit = (decimal)_settings.Calculator.SnappShop.PriceBalanceUnit;
                        switch (_settings.Calculator.SnappShop.PriceBalanceType)
                        {
                            case PriceBalanceType.Minus:
                                priceGetBox = productBoxPrice - priceBalanceUnit;
                                break;
                            case PriceBalanceType.Sum:
                                priceGetBox = productBoxPrice + priceBalanceUnit;
                                break;
                        }
                    }
                    else if (_settings.Calculator.SnappShop.PriceBalancePercentage > 0)
                    {
                        switch (_settings.Calculator.SnappShop.PriceBalanceType)
                        {
                            case PriceBalanceType.Minus:
                                priceGetBox = productBoxPrice - (productBoxPrice * (_settings.Calculator.SnappShop.PriceBalancePercentage / 100));
                                break;
                            case PriceBalanceType.Sum:
                                priceGetBox = productBoxPrice * (1 + (_settings.Calculator.SnappShop.PriceBalancePercentage / 100));
                                break;
                        }
                    }
                    #endregion

                    long mainPrice = 0;
                    bool canGetBox = false;
                    var roundedFloorPrice = RoundPriceCeiling(enginePric.FloorPrice, _settings.Calculator.RoundPriceRatio);

                    if (_settings.Calculator.SnappShop.OnlyBoxMode)
                    {
                        var baseBoxPrice = productBoxPrice;
                        var adjustedBoxPrice = priceGetBox > 0 ? priceGetBox : baseBoxPrice;
                        var candidateBoxPrice = RoundPrice(adjustedBoxPrice, _settings.Calculator.RoundPriceRatio);

                        if (candidateBoxPrice < roundedFloorPrice)
                        {
                            candidateBoxPrice = roundedFloorPrice;
                        }

                        if (baseBoxPrice <= 0 || candidateBoxPrice > baseBoxPrice)
                        {
                            _logger.Information(
                                "{Method}: OnlyBoxMode: FloorPrice above BuyBox price. Cannot win box safely, skipping. Link={Link}, Color={Color}, Floor={Floor}, BuyBox={Box}",
                                GetThis(),
                                link,
                                color,
                                enginePric.FloorPrice,
                                baseBoxPrice);
                            healthRecord.NoStock++;
                            skipFloorPriceHigh++;
                            continue;
                        }

                        mainPrice = candidateBoxPrice;
                        canGetBox = true;

                        _logger.Information(
                            "{Method}: OnlyBoxMode: Pricing to win BuyBox. Link={Link}, Color={Color}, BuyPrice={BuyPrice}, Floor={Floor}, BuyBox={BuyBox}, BalancePrice={Balance}, FinalPrice={FinalPrice}",
                            GetThis(),
                            link,
                            color,
                            buyPriceOverride,
                            enginePric.FloorPrice,
                            baseBoxPrice,
                            adjustedBoxPrice,
                            mainPrice);
                    }
                    else
                    {
                        // ==== FIX RC1 (Part 2): FloorPriceOnly mode - use floor price directly when BuyBox missing ====
                        if (useFloorPriceFallback)
                        {
                            mainPrice = roundedFloorPrice;
                            canGetBox = false;
                        }
                        else
                        {
                            var priceAfterDiscount = RoundPrice(priceGetBox, _settings.Calculator.RoundPriceRatio);

                            if (enginePric.SellingPrice > 0 && priceAfterDiscount > enginePric.SellingPrice)
                            {
                                mainPrice = priceAfterDiscount;
                                canGetBox = true;
                            }
                            else if (enginePric.SellingPrice > 0)
                            {
                                mainPrice = enginePric.SellingPrice;
                                canGetBox = false;
                            }
                        }
                    }

                    if (mainPrice <= 0)
                    {
                        healthRecord.NoStock++;
                        skipZeroPrice++;
                        continue;
                    }

                    dynamic? snappProduct = null;

                    if (_settings.Calculator.SnappShop.UseTokenApi)
                    {
                        // Try multiple fallback strategies to find the SnappShopProduct
                        SnappShopProduct? snpPrd = matchedSnappProduct;

                        // Fallback 1: Try link + color match
                        if (snpPrd == null)
                        {
                            snpPrd = snappShopProducts.FirstOrDefault(q =>
                                !string.IsNullOrWhiteSpace(q.Link) &&
                                q.Link!.Contains(link.Replace("?nip", ""), StringComparison.OrdinalIgnoreCase) &&
                                string.Equals(q.Color?.Trim(), color?.Trim(), StringComparison.OrdinalIgnoreCase));
                        }

                        // Fallback 2: Try by ProductNumber + color (extracted from link)
                        if (snpPrd == null)
                        {
                            var productNumLong = ExtractProductNumberFromLink(normalizedLink);
                            if (productNumLong.HasValue)
                            {
                                snpPrd = snappShopProducts.FirstOrDefault(q =>
                                    q.ProductNumber == productNumLong.Value &&
                                    string.Equals(q.Color?.Trim(), color?.Trim(), StringComparison.OrdinalIgnoreCase));
                            }
                        }

                        // Fallback 3: Try by ProductNumber only (ignore color mismatch)
                        if (snpPrd == null)
                        {
                            var productNumLong = ExtractProductNumberFromLink(normalizedLink);
                            if (productNumLong.HasValue)
                            {
                                snpPrd = snappShopProducts.FirstOrDefault(q => q.ProductNumber == productNumLong.Value);
                                if (snpPrd != null)
                                {
                                    _logger.Information("{Method}: Using ProductNumber fallback (color mismatch). Link={Link}, RequestedColor={Color}, FoundColor={FoundColor}",
                                        GetThis(), normalizedLink, color, snpPrd.Color);
                                }
                            }
                        }

                        if (snpPrd != null)
                        {
                            snappProduct = new
                            {
                                Id = snpPrd.UniqId,
                                ProductNumber = snpPrd.ProductNumber,
                                Sku = snpPrd.Sku
                            };
                        }
                    }
                    else
                    {
                        snappProduct = await SnappShopProductAsync(panelToken, shopCode, color, link);
                    }

                    if (snappProduct == null)
                    {
                        skipNoSnappProduct++;
                        _logger.Warning("{Method}: No SnappShopProduct found to update. Link={Link}, Color={Color}, MatchedSnappProduct={HasMatch}",
                            GetThis(), normalizedLink, color, matchedSnappProduct != null);
                        continue;
                    }

                    successCount++;
                    healthRecord.Success++;

                    // Track this success for smart inventory reset
                    successRecords.Add(new SuccessRecord
                    {
                        SnappShopProductId = snappProduct.Id,
                        Price = mainPrice,
                        SupplierKey = enginePric.Shop.ToString()
                    });

                    Domains.ProductPriceUpdate productPriceUpdate = new()
                    {
                        IsSystemic = true,
                        Link = enginePric.Link ?? "",
                        Shop = enginePric.Shop,
                        PriceUpdateId = priceUpdate.Id,
                        ProductId = enginePric.ProductId,
                        Price = mainPrice,
                        ProductCode = snappProduct.Id,
                        ProductNumber = snappProduct.ProductNumber,
                        CanGetBox = canGetBox
                    };

                    await dbContext.ProductsPriceUpdate.AddAsync(productPriceUpdate);

                    Domains.Product? selectedProduct = null;
                    if (enginePric.ProductId.HasValue)
                    {
                        selectedProduct = await dbContext.Products.FindAsync(enginePric.ProductId.Value);
                    }

                    // QA Mode: Collect success row for Google Sheets export
                    if (_settings.IsQaMode)
                    {
                        var supplierShop = enginePric.Shop;
                        var supplierName = supplierShop.ToString();
                        var supplierPrice = (long)(buyPriceOverride ?? 0);

                        // Get crawl timestamp from the winning supplier's PriceModel (from SupplierOfferPrices.LastCrawledAtUtc)
                        DateTime? crawledAt = priceList.TryGetValue(supplierShop, out var winningPrice)
                            ? winningPrice?.LastCrawledAtUtc
                            : null;

                        // Determine pricing method
                        var pricingMethod = useFloorPriceFallback ? "FloorPriceOnly" : (canGetBox ? "BuyBox" : "MaxMargin");

                        // Determine sync/match method
                        var syncMethod = matchedSnappProduct != null ? "UniqId" : "Link+Color";

                        var qaRow = CalculatorQaRow.CreateSuccess(
                            snappShopId: productCode ?? string.Empty,
                            supplierName: supplierName,
                            supplierPrice: supplierPrice,
                            crawledAt: crawledAt,
                            finalPrice: mainPrice,
                            winBuyBox: canGetBox ? 1 : 0,
                            winAdi: 0,
                            winSarfe: 0,
                            winExpress: 0,
                            syncMethod: syncMethod,
                            pricingMethod: pricingMethod);

                        qaRow.Link = normalizedLink;
                        qaRow.Color = color;
                        qaRow.BuyBoxPrice = productBox != null ? (long)productBoxPrice : null;
                        qaRow.FloorPrice = (long)enginePric.FloorPrice;
                        qaRow.BuyPriceDetected = buyPriceOverride.HasValue;
                        qaRow.CategoryId = categoryInfo.CategoryId;
                        qaRow.CategoryTitle = categoryInfo.CategoryTitle;
                        qaRow.MatchStrategy = syncMethod;

                        qaRows.Add(qaRow);
                        qaCounters.QaRowsPrepared++;
                        qaCounters.QaRowsWithSupplier++;
                        qaCounters.IncrementMatchStrategy(syncMethod);
                    }

                    var canonicalVariant =
                        await ResolveVariantForProductAsync(dbContext, selectedProduct);
                    if (canonicalVariant != null)
                    {
                        SupplierCandidate? selectedCandidate = supplierCandidates
                            .FirstOrDefault(candidate =>
                                candidate.Shop == enginePric.Shop &&
                                candidate.Price == (decimal)enginePric.PurchasePrice);

                        SupplierOffer? selectedOffer = null;
                        foreach (var candidate in supplierCandidates)
                        {
                            var offer = PersistSupplierOffer(
                                dbContext,
                                canonicalVariant.Id,
                                vendorKeyForRun,
                                candidate,
                                persistedSupplierOffers);

                            if (selectedCandidate != null && candidate == selectedCandidate)
                            {
                                selectedOffer = offer;
                            }
                        }

                        var snapshot = new PurchasePriceSnapshot
                        {
                            VendorKey = vendorKeyForRun,
                            VWareProductVariantId = canonicalVariant.Id,
                            SelectedOfferId = selectedOffer?.Id,
                            PurchasePrice = enginePric.PurchasePrice,
                            Shop = enginePric.Shop,
                            RunId = priceUpdate.Id
                        };

                        await dbContext.PurchasePriceSnapshots.AddAsync(snapshot);
                        var hasSelectedOffer = selectedOffer != null;
                        _logger.Information(
                            "{Method}: PurchasePriceSnapshot persisted. VariantId={VariantId}, Shop={Shop}, PurchasePrice={Price}, HasSelectedOffer={HasOffer}, SelectedOfferId={OfferId}",
                            GetThis(),
                            canonicalVariant.Id,
                            snapshot.Shop,
                            snapshot.PurchasePrice,
                            hasSelectedOffer,
                            snapshot.SelectedOfferId);

                        if (!hasSelectedOffer && enginePric.PurchasePrice > 0)
                        {
                            var reason = supplierCandidates.Count == 0
                                ? "No supplier candidates survived filtering."
                                : "No persisted candidate matched the chosen shop/price.";
                            _logger.Warning(
                                "{Method}: PurchasePriceSnapshot for VariantId={VariantId} has no SelectedOfferId. Reason={Reason}, PurchasePrice={Price}",
                                GetThis(),
                                canonicalVariant.Id,
                                reason,
                                snapshot.PurchasePrice);
                        }
                    }
                    else
                    {
                        _logger.Warning(
                            "{Method}: Unable to resolve canonical variant for ProductId={ProductId}. Snapshot skipped.",
                            GetThis(),
                            enginePric.ProductId);
                    }

                    int capacity = _settings.Calculator.SnappShop.MaximumOrder;
                    int stock = _settings.Calculator.SnappShop.Stock;
                    long price;
                    long? specialPrice = null;
                    ProductUpdate_HasDiscount hasDiscount;
                    string? specialPriceStartAt;
                    string? specialPriceEndAt;
                    int? specialPriceStock;

                    if (_settings.Calculator.DiscountPercentage > 0)
                    {
                        var discountPercentage = 1 + (_settings.Calculator.DiscountPercentage / 100);
                        price = RoundPrice(mainPrice * discountPercentage, _settings.Calculator.RoundPriceRatio);
                        specialPrice = mainPrice;
                        hasDiscount = new ProductUpdate_HasDiscount { Id = "1", Label = "yes", Value = "yes" };
                        // Use Tehran business time for SnappShop discount windows (Gregorian format)
                        var nowUtc = _clock.UtcNow;
                        var deliveryDays = _settings.Calculator.SnappShop.DeliveryPeriodToWarehouseDay;
                        specialPriceStartAt = _clock.FormatTehran(nowUtc, "yyyy-MM-dd HH:mm:ss");
                        specialPriceEndAt = _clock.FormatTehran(nowUtc.AddDays(deliveryDays), "yyyy-MM-dd HH:mm:ss");
                        specialPriceStock = stock;
                    }
                    else
                    {
                        price = mainPrice;
                        hasDiscount = new ProductUpdate_HasDiscount { Id = "0", Label = "no", Value = "no" };
                        specialPriceStartAt = null;
                        specialPriceEndAt = null;
                        specialPriceStock = null;
                    }

                    if (_settings.Calculator.SnappShop.UseTokenApi)
                    {
                        var productUpdate = new ProductAutomationLUpdate_Product
                        {
                            Id = snappProduct.Id,
                            Sku = snappProduct.Sku ?? string.Empty,
                            Price = price,
                            Stock = stock,
                            Capacity = capacity
                        };

                        ProductsUpdateList.Add(productUpdate);
                    }
                    else
                    {
                        var productUpdateRequest = new ProductUpdateModel
                        {
                            Price = price,
                            Stock = stock,
                            Capacity = capacity,
                            LeadTime = _settings.Calculator.SnappShop.LeadTime,
                            HasDiscount = hasDiscount,
                            SpecialPrice = specialPrice,
                            SpecialPriceStock = specialPriceStock,
                            SpecialPriceStartAt = specialPriceStartAt,
                            SpecialPriceEndAt = specialPriceEndAt,
                            HasExpressDelivery = _settings.Calculator.SnappShop.HasExpressDelivery,
                            WarehouseStock = "0",
                            Active = true,
                            Sku = snappProduct.Sku ?? string.Empty
                        };

                        // QA Mode Guard: Block SnappShop API calls in QA mode
                        if (_settings.IsQaMode)
                        {
                            _logger.Warning("{Method}: QA MODE - Skipping Panel API update for {Id}. Would have set Price={Price}",
                                GetThis(), snappProduct.Id, productUpdateRequest.Price);
                            Console.WriteLine($"QA MODE: Skipped Panel API update for {snappProduct.Id}");
                        }
                        else
                        {
                            SnappShopApiGuard.ValidateApiCall("PanelProductService.ProductUpdateAsync");
                            PanelProductService productService = new();
                            var resultUpdate = await productService.ProductUpdateAsync(panelToken, shopCode, snappProduct.Id, productUpdateRequest);

                            Console.WriteLine("resultUpdate: " + resultUpdate.IsSuccess.ToString());

                            if (resultUpdate != null && resultUpdate.IsSuccess)
                            {
                                await SaveChangesHandlingVariantConflictsAsync(dbContext);
                                Console.WriteLine("Insert: " + productPriceUpdate.Id);
                                indxUpdate++;
                            }
                            else if (resultUpdate != null && resultUpdate.IsFailed)
                            {
                                var msg = GetAllResultErrorMessages(resultUpdate.Errors);
                                _logger.Error("{Method}: {Message}", GetThis(), msg);
                                Console.WriteLine("Error: " + msg);
                            }
                        }
                    }

                    Console.WriteLine("Finish Task: " + indx);
                    indx++;
                }
                catch (Exception ex)
                {
                    var msg = ex.Message;
                    if (ex.InnerException != null && !string.IsNullOrEmpty(ex.InnerException.Message))
                        msg += $", Inner: {ex.InnerException.Message}";

                    _logger.Error("{Method}: {Message}", GetThis(), msg);
                    Console.WriteLine("Error: " + msg);
                }
                finally
                {
                    rowWatch.Stop();
                    totalDurationMs += rowWatch.Elapsed.TotalMilliseconds;
                }
            }

            // === CALCULATOR RUN SUMMARY ===
            _logger.Warning("{Method}: === CALCULATOR RUN SUMMARY ===", GetThis());
            _logger.Warning("{Method}: Run Mode: {Mode}", GetThis(), _settings.IsQaMode ? "QA (No API Updates)" : "LIVE");
            _logger.Warning("{Method}: Total items processed: {Total}", GetThis(), filteredValues.Count);
            _logger.Warning("{Method}: Skip reasons breakdown:", GetThis());
            _logger.Warning("{Method}:   - NoPriceList (no supplier data): {Count}", GetThis(), skipNoPriceList);
            _logger.Warning("{Method}:   - EmptyLink: {Count}", GetThis(), skipEmptyLink);
            _logger.Warning("{Method}:   - NoSupplierPrices (no buy price > 0): {Count}", GetThis(), skipNoSupplierPrices);
            _logger.Warning("{Method}:   - NoEngine (engine returned null): {Count}", GetThis(), skipNoEngine);
            _logger.Warning("{Method}:   - NoProductBox (no BuyBox found): {Count}", GetThis(), skipNoProductBox);
            _logger.Warning("{Method}:   - FloorPriceHigh (floor > buybox): {Count}", GetThis(), skipFloorPriceHigh);
            _logger.Warning("{Method}:   - ZeroPrice (mainPrice <= 0): {Count}", GetThis(), skipZeroPrice);
            _logger.Warning("{Method}:   - NoSnappProduct (can't find product to update): {Count}", GetThis(), skipNoSnappProduct);
            _logger.Warning("{Method}: SUCCESS count: {Success}", GetThis(), successCount);
            if (_settings.IsQaMode)
            {
                _logger.Warning("{Method}: QA MODE: API calls blocked, {Count} products would have been updated", GetThis(), successCount);
            }
            _logger.Warning("{Method}: === END SUMMARY ===", GetThis());

            // === POST-CALCULATION: Update tracking and incremental reset ===
            var smartResetEnabledPost = _configuration.GetValue<bool>("SmartInventoryReset:Enabled", true);

            if (smartResetEnabledPost && !_settings.IsQaMode)
            {
                _logger.Information("{Method}: Updating success tracking...", GetThis());

                // Update tracking table with current run's successes
                await _smartResetter.UpdateTrackingAfterRunAsync(successRecords, crawlerRun.Id);

                // Perform incremental reset for products that lost prices (only if not first run)
                var isFirstRunPost = successRecords.Count == 0 ? true : !(await _successTracker.IsFirstRunAsync());
                if (isFirstRunPost && successRecords.Count > 0)
                {
                    var currentSuccessIds = successRecords.Select(r => r.SnappShopProductId).ToHashSet(StringComparer.OrdinalIgnoreCase);
                    var smartResult = await _smartResetter.DetermineResetAsync(currentSuccessIds);

                    if (!smartResult.RequiresFullReset && smartResult.ProductsToReset.Count > 0)
                    {
                        _logger.Warning("{Method}: Resetting {Count} products that lost prices...",
                            GetThis(), smartResult.ProductsToReset.Count);
                        Console.WriteLine($"Resetting {smartResult.ProductsToReset.Count} products that lost prices...");

                        await ResetSpecificProductsStockAsync(smartResult.ProductsToReset);
                    }
                }
            }
            // === END POST-CALCULATION ===

            // QA Mode: Write results to Google Sheets SnappShopQA tab
            if (_settings.IsQaMode && qaRows.Count > 0)
            {
                _logger.Warning("{Method}: QA MODE - Writing {Count} rows to Google Sheets SnappShopQA tab...", GetThis(), qaRows.Count);
                try
                {
                    var sheetsQaSink = new GoogleSheetsQaSink();
                    var sinkResult = await sheetsQaSink.SaveAsync(qaRows);

                    if (sinkResult.Success)
                    {
                        _logger.Warning("{Method}: QA MODE - Google Sheets export SUCCESS. Written={Written}, Matched={Matched}, Missing={Missing}, Duration={Duration}ms",
                            GetThis(), sinkResult.RowsWritten, sinkResult.RowsMatched, sinkResult.RowsMissing, sinkResult.Duration.TotalMilliseconds);
                        qaCounters.QaRowsWritten = sinkResult.RowsWritten;
                        qaCounters.QaRowsMatchedInSheet = sinkResult.RowsMatched;
                        qaCounters.QaRowsMissingInSheet = sinkResult.RowsMissing;
                    }
                    else
                    {
                        _logger.Error("{Method}: QA MODE - Google Sheets export FAILED: {Error}", GetThis(), sinkResult.Error);
                        qaCounters.QaRowsFailedWrite = sinkResult.RowsFailed;
                    }

                    // Log QA counters summary
                    _logger.Warning("{Method}: === QA MODE COUNTERS ===", GetThis());
                    _logger.Warning("{Method}: QA Rows Prepared: {Count}", GetThis(), qaCounters.QaRowsPrepared);
                    _logger.Warning("{Method}: QA Rows With Supplier: {Count}", GetThis(), qaCounters.QaRowsWithSupplier);
                    _logger.Warning("{Method}: QA Rows Matched in Sheet: {Count}", GetThis(), qaCounters.QaRowsMatchedInSheet);
                    _logger.Warning("{Method}: QA Rows Missing in Sheet: {Count}", GetThis(), qaCounters.QaRowsMissingInSheet);
                    _logger.Warning("{Method}: QA Rows Written: {Count}", GetThis(), qaCounters.QaRowsWritten);
                    _logger.Warning("{Method}: Match Strategy - UniqId: {Count}", GetThis(), qaCounters.MatchedByUniqId);
                    _logger.Warning("{Method}: Match Strategy - Link+Color: {Count}", GetThis(), qaCounters.MatchedByLinkColor);
                    _logger.Warning("{Method}: === END QA COUNTERS ===", GetThis());
                }
                catch (Exception ex)
                {
                    _logger.Error(ex, "{Method}: QA MODE - Google Sheets export failed with exception", GetThis());
                }
            }

            if (pendingCategoryUpdates.Count > 0)
            {
                var uniqIds = pendingCategoryUpdates.Keys.ToList();
                var dbProductsToUpdate = dbContext.SnappShopProducts
                    .Where(p => uniqIds.Contains(p.UniqId))
                    .ToList();

                foreach (var dbProd in dbProductsToUpdate)
                {
                    if (pendingCategoryUpdates.TryGetValue(dbProd.UniqId, out var update))
                    {
                        if (string.IsNullOrWhiteSpace(dbProd.CategoryId) && !string.IsNullOrWhiteSpace(update.CategoryId))
                            dbProd.CategoryId = update.CategoryId;

                        if (string.IsNullOrWhiteSpace(dbProd.CategoryTitle) && !string.IsNullOrWhiteSpace(update.CategoryTitle))
                            dbProd.CategoryTitle = update.CategoryTitle;
                    }
                }

                await SaveChangesHandlingVariantConflictsAsync(dbContext);
            }

            if (_settings.Calculator.SnappShop.UseTokenApi && ProductsUpdateList.Count > 0)
            {
                await SaveChangesHandlingVariantConflictsAsync(dbContext);

                ProductsUpdateList = ProductsUpdateList
                    .Where(p => !string.IsNullOrWhiteSpace(p.Id))
                    .DistinctBy(p => p.Id)
                    .ToList();

                // QA Mode Guard: Block Automation API batch updates in QA mode
                if (_settings.IsQaMode)
                {
                    _logger.Warning("{Method}: QA MODE - Skipping Automation API batch update for {Count} products",
                        GetThis(), ProductsUpdateList.Count);
                    Console.WriteLine($"QA MODE: Skipped Automation API batch update for {ProductsUpdateList.Count} products");
                    // In QA mode, we still want to report success for logging purposes
                    indxUpdate = ProductsUpdateList.Count;
                }
                else
                {
                    SnappShopApiGuard.ValidateApiCall("AutomationProductService.ProductUpdateAsync");
                    var automationToken = await GetSnappShopAutomationTokenAsync();
                    AutomationProductService pService = new();

                    List<string> errList = new();
                    int batchSize = 50;

                    ProductAutomationLUpdateModel productLst = new();

                    for (int index = 0; index < ProductsUpdateList.Count; index += batchSize)
                    {
                        var puList = ProductsUpdateList
                            .Skip(index)
                            .Take(batchSize)
                            .ToList();

                        productLst.Products = puList;

                        var resultUpdate = await pService.ProductUpdateAsync(
                            automationToken,
                            shopCode,
                            productLst,
                            _settings.Calculator.SnappShop.UserAgent);

                        if (resultUpdate != null && resultUpdate.IsSuccess)
                        {
                            indxUpdate++;

                            // لاگ پیام‌های SnappShop Automation
                            foreach (var product in resultUpdate.Value)
                            {
                                foreach (var msg in product.Messages)
                                {
                                    errList.Add($"id: {product.Id} - {msg}");
                                }
                            }
                        }
                        else if (resultUpdate != null && resultUpdate.IsFailed)
                        {
                            var msg = $"{GetThis()}: {GetAllResultErrorMessages(resultUpdate.Errors)}";
                            errList.Add(msg);
                        }
                        else
                        {
                            errList.Add("Error in Product Update Service!");
                        }
                    }

                    if (errList.Count > 0)
                    {
                        _logger.Error("{Method}: {Message}", GetThis(), GetAllResultErrorMessages(errList));
                        result = false;
                    }
                    else
                    {
                        result = true;
                    }
                } // end of Live mode else block

                stopwatch.Stop();
                var endedAtTehran = _clock.TehranNow;
                _logger.Warning("Calculate and Update SnappShop Admin (Duration: {Duration})", stopwatch.Elapsed);

                Console.WriteLine();
                Console.WriteLine($"End of Run SnappShop Admin at {_clock.FormatTehran(endedAtTehran, "yyyy-MM-dd HH:mm:ss")} (Duration: {stopwatch.Elapsed})");
                Console.WriteLine();
                Console.WriteLine("Product Updated: " + indxUpdate);
            }

            healthRecord.AvgDurationMs = healthRecord.TotalUrls > 0 ? totalDurationMs / healthRecord.TotalUrls : 0;
            healthRecord.IsHealthy = healthRecord.Success > 0 && healthRecord.ParseErrors < healthRecord.TotalUrls * 0.3 && healthRecord.HttpErrors < healthRecord.TotalUrls * 0.3;
            _healthLogger.Information("CrawlerHealth {@Health}", healthRecord);

        }

        catch (Exception ex)
        {
            var msg = ex.Message;
            if (ex.InnerException != null && !string.IsNullOrEmpty(ex.InnerException.Message))
                msg += $", Inner: {ex.InnerException.Message}";

            _logger.Error("{Method}: {Message}", GetThis(), msg);
            result = false;
        }
        finally
        {
            dbContext.Dispose();
        }

        return result;
    }

    private Dictionary<string, ProductList_Data> BuildPanelProductLookup(List<ProductList_Data>? productListData)
    {
        var dict = new Dictionary<string, ProductList_Data>(StringComparer.OrdinalIgnoreCase);
        if (productListData == null)
            return dict;

        foreach (var product in productListData)
        {
            if (product == null || string.IsNullOrWhiteSpace(product.Url))
                continue;

            var normalized = NormalizeSnappShopLink(product.Url);
            if (string.IsNullOrWhiteSpace(normalized))
                continue;

            if (!dict.ContainsKey(normalized))
                dict[normalized] = product;
        }

        return dict;
    }

    private (string? CategoryId, string? CategoryTitle) DetermineCategory(
        SnappShopProduct? snappProduct,
        ProductList_Data? panelProduct,
        string normalizedLink,
        Dictionary<string, (string CategoryId, string? CategoryTitle)>? panelCategoryLookup)
    {
        string? categoryId = snappProduct?.CategoryId;
        string? categoryTitle = snappProduct?.CategoryTitle;

        if (panelCategoryLookup != null &&
            !string.IsNullOrWhiteSpace(normalizedLink) &&
            panelCategoryLookup.TryGetValue(normalizedLink, out var panelCategory))
        {
            categoryId ??= panelCategory.CategoryId;
            categoryTitle ??= panelCategory.CategoryTitle ?? panelCategory.CategoryId;
        }

        if (panelProduct != null &&
            string.IsNullOrWhiteSpace(categoryId) &&
            !string.IsNullOrWhiteSpace(panelProduct.Url) &&
            panelCategoryLookup != null)
        {
            var panelNormalized = NormalizeSnappShopLink(panelProduct.Url);
            if (!string.IsNullOrWhiteSpace(panelNormalized) &&
                panelCategoryLookup.TryGetValue(panelNormalized, out var panelCategoryFromProduct))
            {
                categoryId ??= panelCategoryFromProduct.CategoryId;
                categoryTitle ??= panelCategoryFromProduct.CategoryTitle ?? panelCategoryFromProduct.CategoryId;
            }
        }

        var profileById = FindCategoryProfileById(categoryId);
        if (profileById != null)
        {
            categoryTitle ??= profileById.CategoryName ?? profileById.CategoryKey;
        }
        else if (!string.IsNullOrWhiteSpace(categoryTitle))
        {
            var normalized = NormalizeCategoryKey(categoryTitle);
            var profileByTitle = FindCategoryProfileByNormalizedKey(normalized);
            if (profileByTitle != null)
            {
                categoryId = profileByTitle.CategoryKey;
                categoryTitle = profileByTitle.CategoryName ?? profileByTitle.CategoryKey;
            }
        }

        return (categoryId, categoryTitle);
    }

    private void AddPanelCategoriesToLookup(
        Dictionary<string, (string CategoryId, string? CategoryTitle)> lookup,
        IEnumerable<ProductList_Data> items,
        string categoryId)
    {
        if (lookup == null || string.IsNullOrWhiteSpace(categoryId))
            return;

        var profile = FindCategoryProfileById(categoryId);
        var categoryTitle = profile?.CategoryName ?? profile?.CategoryKey ?? categoryId;

        foreach (var item in items ?? Enumerable.Empty<ProductList_Data>())
        {
            if (item == null || string.IsNullOrWhiteSpace(item.Url))
                continue;

            var normalized = NormalizeSnappShopLink(item.Url);
            if (string.IsNullOrWhiteSpace(normalized))
                continue;

            lookup[normalized] = (categoryId, categoryTitle);
        }
    }

    // ==== FIX RC2: SnappShop UniqId as Primary Key ====
    private SnappShopProduct? FindSnappShopProduct(
        string link,
        string color,
        List<SnappShopProduct> snappShopProducts,
        string? snappShopVariantId = null)
    {
        if (snappShopProducts == null || snappShopProducts.Count == 0)
            return null;

        // ==== FIX RC2: Try UniqId (SnappShop variant ID) first - deterministic match ====
        if (!string.IsNullOrWhiteSpace(snappShopVariantId))
        {
            var matchByUniqId = snappShopProducts.FirstOrDefault(q =>
                string.Equals(q.UniqId, snappShopVariantId, StringComparison.OrdinalIgnoreCase));

            if (matchByUniqId != null)
            {
                _logger.Debug("{Method}: Matched by UniqId={UniqId}", "FindSnappShopProduct", snappShopVariantId);
                return matchByUniqId;
            }

            // Log fallback when UniqId provided but not found
            _logger.Warning(
                "{Method}: UniqId provided but not found in SnappShopProducts. UniqId={UniqId}, Falling back to legacy matching. Link={Link}, Color={Color}",
                "FindSnappShopProduct", snappShopVariantId, link, color);
        }

        // ==== Legacy matching (existing logic) ====
        var normalizedLink = NormalizeSnappShopLink(link)?.Replace("?nip", "", StringComparison.OrdinalIgnoreCase) ?? string.Empty;
        if (string.IsNullOrWhiteSpace(normalizedLink))
            return null;

        // Extract product number from link (e.g., /product/snp-723910144 -> 723910144)
        long? productNumberFromLink = ExtractProductNumberFromLink(normalizedLink);

        // First try to match by link AND color (case-insensitive)
        var matchWithColor = snappShopProducts.FirstOrDefault(q =>
            !string.IsNullOrWhiteSpace(q.Link) &&
            NormalizeSnappShopLink(q.Link!)!.Contains(normalizedLink, StringComparison.OrdinalIgnoreCase) &&
            string.Equals(q.Color?.Trim(), color?.Trim(), StringComparison.OrdinalIgnoreCase));

        if (matchWithColor != null)
        {
            _logger.Debug("{Method}: Matched by Link+Color (legacy)", "FindSnappShopProduct");
            return matchWithColor;
        }

        // Try to match by link only
        var matchByLink = snappShopProducts.FirstOrDefault(q =>
            !string.IsNullOrWhiteSpace(q.Link) &&
            NormalizeSnappShopLink(q.Link!)!.Contains(normalizedLink, StringComparison.OrdinalIgnoreCase));

        if (matchByLink != null)
        {
            _logger.Debug("{Method}: Matched by Link only (legacy)", "FindSnappShopProduct");
            return matchByLink;
        }

        // Fall back: match by ProductNumber (for cases where sheet has snp-{product_number} instead of snp-{parent_product_number})
        if (productNumberFromLink.HasValue)
        {
            // First try with color
            var matchByProductNumberWithColor = snappShopProducts.FirstOrDefault(q =>
                q.ProductNumber == productNumberFromLink.Value &&
                string.Equals(q.Color?.Trim(), color?.Trim(), StringComparison.OrdinalIgnoreCase));

            if (matchByProductNumberWithColor != null)
            {
                _logger.Debug("{Method}: Matched by ProductNumber+Color (legacy)", "FindSnappShopProduct");
                return matchByProductNumberWithColor;
            }

            // Try ParentProductId match with color
            var productNumberStr = productNumberFromLink.Value.ToString();
            var matchByParentWithColor = snappShopProducts.FirstOrDefault(q =>
                q.ParentProductId == productNumberStr &&
                string.Equals(q.Color?.Trim(), color?.Trim(), StringComparison.OrdinalIgnoreCase));

            if (matchByParentWithColor != null)
            {
                _logger.Debug("{Method}: Matched by ParentProductId+Color (legacy)", "FindSnappShopProduct");
                return matchByParentWithColor;
            }

            // ProductNumber only (without color)
            var matchByProductNumber = snappShopProducts.FirstOrDefault(q => q.ProductNumber == productNumberFromLink.Value);
            if (matchByProductNumber != null)
            {
                _logger.Debug("{Method}: Matched by ProductNumber only (legacy)", "FindSnappShopProduct");
                return matchByProductNumber;
            }

            // ParentProductId only (without color)
            var matchByParent = snappShopProducts.FirstOrDefault(q => q.ParentProductId == productNumberStr);
            if (matchByParent != null)
            {
                _logger.Debug("{Method}: Matched by ParentProductId only (legacy)", "FindSnappShopProduct");
                return matchByParent;
            }
        }

        return null;
    }

    private static long? ExtractProductNumberFromLink(string normalizedLink)
    {
        // Extract number from patterns like /product/snp-723910144
        var match = System.Text.RegularExpressions.Regex.Match(normalizedLink, @"snp-(\d+)");
        if (match.Success && long.TryParse(match.Groups[1].Value, out var number))
            return number;
        return null;
    }

    private async Task<dynamic?> SnappShopProductAsync(string token, string shopCode, string color, string link)
    {
        var normalizedLink = NormalizeSnappShopLink(link)?.Replace("?nip", "", StringComparison.OrdinalIgnoreCase) ?? string.Empty;
        if (string.IsNullOrWhiteSpace(normalizedLink))
            return null;

        using var dbContext = _dbService.DbContext();
        var snpPrd = dbContext.SnappShopProducts.FirstOrDefault(q =>
            !string.IsNullOrWhiteSpace(q.Link) &&
            NormalizeSnappShopLink(q.Link!)!.Contains(normalizedLink, StringComparison.OrdinalIgnoreCase) &&
            string.Equals(q.Color, color, StringComparison.OrdinalIgnoreCase));

        if (snpPrd != null)
        {
            return new
            {
                Id = snpPrd.UniqId,
                ProductNumber = snpPrd.ProductNumber,
                Sku = snpPrd.Sku
            };
        }

        return null;
    }

    private CategoryPricingProfile? FindCategoryProfileById(string? categoryId)
    {
        if (string.IsNullOrWhiteSpace(categoryId))
            return null;

        var pricing = _settings.Calculator.SnappShop.CategoryPricing;
        var profiles = pricing?.CategoryProfiles ?? new List<CategoryPricingProfile>();

        return profiles.FirstOrDefault(p => p.CategoryKey.Equals(categoryId, StringComparison.OrdinalIgnoreCase));
    }

    private CategoryPricingProfile? FindCategoryProfileByNormalizedKey(string? normalizedKey)
    {
        if (string.IsNullOrWhiteSpace(normalizedKey))
            return null;

        var pricing = _settings.Calculator.SnappShop.CategoryPricing;
        var profiles = pricing?.CategoryProfiles ?? new List<CategoryPricingProfile>();

        return profiles.FirstOrDefault(p =>
            NormalizeCategoryKey(p.CategoryKey) == normalizedKey ||
            NormalizeCategoryKey(p.CategoryName) == normalizedKey);
    }

    private CategoryPricingProfile ResolveCategoryProfile(string? categoryId, string? categoryTitle, string? normalizedLookup = null)
    {
        var pricing = _settings.Calculator.SnappShop.CategoryPricing;
        if (pricing == null)
        {
            return new CategoryPricingProfile
            {
                CategoryKey = "default",
                CommissionRate = _settings.Calculator.SnappShop.Commission,
                InfrastructureFeeRate = _settings.Calculator.SnappShop.InfrastructureFeeRate,
                TargetMarginPercent = _settings.Calculator.MinimumProfitPercentage,
                MinMarginPercent = _settings.Calculator.MinimumProfitPercentage,
                MaxMarginPercent = _settings.Calculator.MaximumProfitPercentage
            };
        }

        var profiles = pricing.CategoryProfiles ?? new List<CategoryPricingProfile>();
        var defaultProfile = pricing.DefaultProfile ?? new CategoryPricingProfile
        {
            CategoryKey = "default",
            CommissionRate = _settings.Calculator.SnappShop.Commission,
            InfrastructureFeeRate = _settings.Calculator.SnappShop.InfrastructureFeeRate,
            TargetMarginPercent = _settings.Calculator.MinimumProfitPercentage,
            MinMarginPercent = _settings.Calculator.MinimumProfitPercentage,
            MaxMarginPercent = _settings.Calculator.MaximumProfitPercentage
        };

        if (!string.IsNullOrWhiteSpace(categoryId))
        {
            var byId = FindCategoryProfileById(categoryId);
            if (byId != null)
            {
                byId.CategoryName ??= byId.CategoryKey;
                _logger.Information("{Method}: Resolved category profile: {CategoryKey} - {CategoryName}", GetThis(), byId.CategoryKey, byId.CategoryName);
                return byId;
            }
        }

        var normalizedTitle = NormalizeCategoryKey(categoryTitle);
        if (string.IsNullOrWhiteSpace(normalizedTitle))
            normalizedTitle = NormalizeCategoryKey(normalizedLookup);

        if (!string.IsNullOrWhiteSpace(normalizedTitle))
        {
            var byTitle = FindCategoryProfileByNormalizedKey(normalizedTitle);
            if (byTitle != null)
            {
                byTitle.CategoryName ??= byTitle.CategoryKey;
                _logger.Information("{Method}: Resolved category profile: {CategoryKey} - {CategoryName}", GetThis(), byTitle.CategoryKey, byTitle.CategoryName);
                return byTitle;
            }
        }

        defaultProfile.CategoryName ??= defaultProfile.CategoryKey;
        _logger.Warning("{Method}: Category profile not found -> using DefaultProfile ({CategoryKey} - {CategoryName}). CategoryId={CategoryId}, CategoryTitle={CategoryTitle}, NormalizedKey={NormalizedKey}", GetThis(), defaultProfile.CategoryKey, defaultProfile.CategoryName, categoryId, categoryTitle, normalizedTitle);
        return defaultProfile;
    }

    private static string NormalizeCategoryKey(string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
            return string.Empty;

        var normalized = value.Trim().ToLowerInvariant();
        var sb = new StringBuilder(normalized.Length);

        foreach (var ch in normalized)
        {
            if (char.IsLetterOrDigit(ch))
                sb.Append(ch);
        }

        return sb.ToString();
    }

    private static bool IsSupplierShop(Domains.Enums.Shop shop) => _supplierShops.Contains(shop);
    private static bool IsOfflineManualShop(Domains.Enums.Shop shop) => _offlineManualShops.Contains(shop);

    private async Task<(bool Success, int StockResetCount, int DisabledCount)> ResetSnappShopInventoryAsync(bool alsoDisable)
    {
        var (stockOk, stockCount) = await ChangeAllProductStockAsync();

        bool success = stockOk;
        int disabledCount = 0;

        if (alsoDisable)
        {
            var (disableOk, disabled) = await DisableAllProductAsync();
            success = success && disableOk;
            disabledCount = disabled;
        }

        return (success, stockCount, disabledCount);
    }

    /// <summary>
    /// Resets stock to 0 for specific products only (not all products).
    /// Used for incremental reset when products lose their prices.
    /// </summary>
    private async Task<(bool Success, int Count)> ResetSpecificProductsStockAsync(List<string> productIds)
    {
        if (productIds == null || productIds.Count == 0)
        {
            return (true, 0);
        }

        var stopwatch = System.Diagnostics.Stopwatch.StartNew();
        _logger.Information("{Method}: Resetting stock for {Count} specific products...", GetThis(), productIds.Count);

        var token = await GetSnappShopAutomationTokenAsync();
        var shopCode = _settings.Calculator.SnappShop.ShopCode;

        try
        {
            var productUpdateList = productIds.Select(id => new ProductAutomationChangeUpdate_Product
            {
                Id = id,
                Stock = 0,
                Price = 1001 // Dummy price for validation
            }).ToList();

            AutomationProductService productService = new();

            int batchSize = 50;
            int delayBetweenBatchesMs = 3000;
            int successCount = 0;
            List<string> errors = new();

            for (int index = 0; index < productUpdateList.Count; index += batchSize)
            {
                var batch = productUpdateList.Skip(index).Take(batchSize).ToList();
                var updateModel = new ProductAutomationChangeUpdateModel { Products = batch };

                var result = await productService.ProductChangeStockAsync(
                    token, shopCode, updateModel, _settings.Calculator.SnappShop.UserAgent);

                if (result != null && result.IsSuccess)
                {
                    successCount += batch.Count;
                }
                else
                {
                    errors.Add($"Batch {index / batchSize + 1} failed");
                }

                if (index + batchSize < productUpdateList.Count)
                {
                    await Task.Delay(delayBetweenBatchesMs);
                }
            }

            stopwatch.Stop();
            _logger.Information("{Method}: Reset {Count}/{Total} products in {Duration}",
                GetThis(), successCount, productIds.Count, stopwatch.Elapsed);

            return (errors.Count == 0, successCount);
        }
        catch (Exception ex)
        {
            _logger.Error(ex, "{Method}: Failed to reset specific products", GetThis());
            return (false, 0);
        }
    }

    private async Task<(bool Success, int DisabledCount)> DisableAllProductAsync()
    {
        var stopwatch = System.Diagnostics.Stopwatch.StartNew();
        bool result = false;
        var panelToken = await GetSnappShopPanelTokenAsync();
        var automationToken = await GetSnappShopAutomationTokenAsync();
        var shopCode = _settings.Calculator.SnappShop.ShopCode;

        List<ProductList_Data> productListData = new();
        List<string> productIdList = new();

        try
        {
            SnappShopAdmin.Services.ProductService productService = new();

            Dictionary<string, string> categories = new()
            {
                { "Mobile", "AqZkDJ" },
                { "WearableGadget", "5Db1Lq" },
                { "Headset", "JqlK0Z" },
                { "Tablet", "rg3QqA" },
                { "SmartWristband", "3gR3W0" },
                { "HomeGamingConsoles", "ngywqR" }
            };

            foreach (var categoryId in categories.Values)
            {
                var pList = await productService.ProductListAsync(panelToken, shopCode, 1, categoryId: categoryId);
                if (pList.IsSuccess && pList.Value.Data != null)
                {
                    productListData = productListData.Concat(pList.Value.Data!).ToList();

                    var totalPages = pList.Value.Meta.Pagination.TotalPages ?? 1;
                    if (totalPages > 1)
                    {
                        for (int i = 2; i <= totalPages; i++)
                        {
                            pList = await productService.ProductListAsync(panelToken, shopCode, i, categoryId: categoryId);
                            if (pList.IsSuccess && pList.Value.Data != null)
                                productListData = productListData.Concat(pList.Value.Data!).ToList();
                            else
                                _logger.Error("{Method}: {Message}", GetThis(), GetAllResultErrorMessages(pList.Errors));
                        }
                    }
                }
                else
                {
                    string msg = "ProductList not found!!!";
                    foreach (var err in pList.Errors)
                        msg += ", " + err;

                    Console.WriteLine(msg);
                    _logger.Error("{Method}: {Message}", GetThis(), msg);
                }
            }

            productIdList = productListData
                .Where(p => p.Active)
                .Select(p => p.Id)
                .Distinct()
                .ToList();

            foreach (var productId in productIdList)
            {
                var rtn = await productService.ProductChangeStatusAsync(
                    automationToken,
                    Status.InActive,
                    shopCode,
                    productId);
                if (rtn.IsFailed)
                    _logger.Error("{Method}: {Message}", GetThis(), GetAllResultErrorMessages(rtn.Errors));
            }

            Console.WriteLine(productIdList.Count + " Disabled");
            Console.WriteLine();

            result = true;
        }
        catch (Exception ex)
        {
            var msg = ex.Message;
            if (ex.InnerException != null && !string.IsNullOrEmpty(ex.InnerException.Message))
                msg += $", Inner: {ex.InnerException.Message}";

            _logger.Error("{Method}: {Message}", GetThis(), msg);
            result = false;
        }

        stopwatch.Stop();
        _logger.Warning("Disabled All Products (Duration: {Duration})", stopwatch.Elapsed);

        return (result, productIdList.Count);
    }

    private async Task<(bool Success, int AffectedCount)> ChangeAllProductStockAsync(int stock = 0)
    {
        var stopwatch = System.Diagnostics.Stopwatch.StartNew();
        Console.WriteLine("Start Change All Product Stock");
        bool result = false;
        var token = await GetSnappShopAutomationTokenAsync();
        var shopCode = _settings.Calculator.SnappShop.ShopCode;
        var dbContext = _dbService.DbContext();

        int affected = 0;

        try
        {
            var products = dbContext.SnappShopProducts
                .Where(p =>
                    !string.IsNullOrWhiteSpace(p.UniqId) &&
                    p.ShopCode == shopCode)
                .ToList();

            List<ProductAutomationChangeUpdate_Product> productUpdateList = new();
            ProductAutomationChangeUpdateModel updateList = new();

            foreach (var product in products)
            {
                ProductAutomationChangeUpdate_Product updProduct = new()
                {
                    Id = product.UniqId,
                    Stock = stock,
                    Price = 1001   // dummy – فقط برای پاس شدن Validation
                };
                productUpdateList.Add(updProduct);
            }

            affected = productUpdateList.Count;
            Console.WriteLine($"All Product: {affected}");

            SnappShopAdmin.Services.Automation.ProductService productService = new();

            List<string> errList = new();
            int batchSize = 50;
            int delayBetweenBatchesMs = 3000;
            int maxRetries = 5;

            for (int index = 0; index < productUpdateList.Count; index += batchSize)
            {
                var puList = productUpdateList.Skip(index).Take(batchSize).ToList();
                updateList.Products = puList;

                int batchNumber = (index / batchSize) + 1;
                bool batchSuccess = false;

                for (int attempt = 0; attempt <= maxRetries; attempt++)
                {
                    if (attempt > 0)
                    {
                        int backoffMs = delayBetweenBatchesMs * (int)Math.Pow(2, attempt);
                        _logger.Warning("Retrying batch #{Batch} (attempt {Attempt}/{MaxRetries}), waiting {Delay}ms...",
                            batchNumber, attempt, maxRetries, backoffMs);
                        await Task.Delay(backoffMs);
                    }

                    var updateResult = await productService.ProductChangeStockAsync(
                        token, shopCode, updateList, _settings.Calculator.SnappShop.UserAgent);

                    if (updateResult != null && updateResult.IsSuccess)
                    {
                        foreach (var product in updateResult.Value)
                        {
                            foreach (var msg in product.Messages)
                            {
                                _logger.Warning(
                                    "{Method}: product: id: {Id}, Sku: {Sku}, msg: {Msg}",
                                    GetThis(),
                                    product.Id,
                                    product.Sku,
                                    msg);
                            }
                        }
                        batchSuccess = true;
                        break;
                    }

                    // Check if rate limited
                    var errMsg = updateResult != null ? GetAllResultErrorMessages(updateResult.Errors) : "";
                    bool isRateLimited = errMsg.Contains("RateLimit");

                    if (!isRateLimited || attempt == maxRetries)
                    {
                        // Non-rate-limit error or exhausted retries
                        if (updateResult != null)
                        {
                            errList.Add($"{GetThis()}: {errMsg}");
                        }
                        else
                        {
                            errList.Add($"{GetThis()}: Error in ProductChangeStockAsync!");
                        }
                        break;
                    }
                }

                Console.WriteLine($"Set Stock for Products in batch #{batchNumber}{(!batchSuccess ? " [FAILED]" : "")}");

                // Throttle between batches to prevent rate limiting
                if (index + batchSize < productUpdateList.Count)
                {
                    await Task.Delay(delayBetweenBatchesMs);
                }
            }

            if (errList.Count > 0)
            {
                _logger.Error("{Method}: {Message}", GetThis(), GetAllResultErrorMessages(errList));
                result = false;
            }
            else
            {
                result = true;
            }
        }
        catch (Exception ex)
        {
            var msg = ex.Message;
            if (ex.InnerException != null && !string.IsNullOrEmpty(ex.InnerException.Message))
                msg += $", Inner: {ex.InnerException.Message}";

            _logger.Error("{Method}: {Message}", GetThis(), msg);
            result = false;
        }
        finally
        {
            dbContext.Dispose();
        }

        Console.WriteLine("Finish Change All Product Stock");
        stopwatch.Stop();
        _logger.Warning("Changed All Products Stock (set to: {Stock}) (Duration: {Duration})", stock, stopwatch.Elapsed);

        return (result, affected);
    }
    #endregion

    #region SnappShopProducts Sync (Upsert)

    /// <summary>
    /// Syncs products from SnappShop automation API to database.
    /// Uses ISnappShopClient.GetVendorProductsAsync() which fetches all products for the vendor.
    /// </summary>
    public async Task<bool> SyncSnappShopProductsToDBAsync()
    {
        string shopCode = _settings.Calculator.SnappShop.ShopCode;

        Console.WriteLine($"[Sync] Using automation API (VendorId/ShopCode: {shopCode})");
        Console.WriteLine("[Sync] Fetching products from SnappShop...");

        List<string> errorList = new();
        ApplicationDbContext? dbContext = null;
        var allVendorProducts = new List<VendorProduct>();

        try
        {
            // Fetch all pages from automation API
            int page = 1;
            int totalPages = 1;

            while (page <= totalPages)
            {
                Console.WriteLine($"[Sync] Fetching page {page}...");
                var result = await _snappShopClient.GetVendorProductsAsync(shopCode, page);

                if (result.Products.Count == 0 && page == 1)
                {
                    Console.WriteLine("[Sync] ERROR: No products returned from API. Token may be expired.");
                    return false;
                }

                allVendorProducts.AddRange(result.Products);
                totalPages = result.TotalPages;

                Console.WriteLine($"[Sync] Page {page}/{totalPages}: {result.Products.Count} products");

                if (result.Products.Count < 20 || page >= totalPages)
                    break;

                page++;
                await Task.Delay(500); // Rate limiting
            }

            Console.WriteLine($"[Sync] Total products fetched: {allVendorProducts.Count}");

            if (allVendorProducts.Count == 0)
            {
                Console.WriteLine("[Sync] No products to sync.");
                return false;
            }

            // Upsert to database
            dbContext = _dbService.DbContext();
            var existingProducts = dbContext.SnappShopProducts
                .ToList()
                .ToDictionary(p => p.UniqId, p => p);

            int insertCount = 0;
            int updateCount = 0;

            foreach (var product in allVendorProducts)
            {
                try
                {
                    var color = product.GetColorValue();
                    var publicUrl = product.GetPublicUrl();

                    // Handle required fields with defaults for NULL values
                    var productId = product.Id;
                    var productNumber = product.ProductNumber ?? 0;
                    var parentProductId = productId; // Use own ID as parent if not available
                    var link = publicUrl ?? $"https://snappshop.ir/product/{productId}";
                    var categoryId = product.Category?.Id ?? "unknown";
                    var categoryTitle = product.Category?.Title ?? "Unknown";

                    if (existingProducts.TryGetValue(product.Id, out var existing))
                    {
                        // Update existing
                        existing.Title = product.Title ?? "";
                        existing.TitleEn = product.TitleEn;
                        existing.ProductId = productId;
                        existing.ProductNumber = productNumber;
                        existing.ParentProductId = existing.ParentProductId ?? parentProductId; // Keep existing parent if available
                        existing.Sku = product.Sku;
                        existing.Link = link;
                        existing.CategoryId = categoryId;
                        existing.CategoryTitle = categoryTitle;
                        existing.WarrantyId = product.Warranty?.Id;
                        existing.WarrantyTitle = product.Warranty?.Title;
                        existing.Color = color;
                        existing.IsActive = true;
                        updateCount++;
                    }
                    else
                    {
                        // Insert new
                        var snappShopProduct = new SnappShopProduct
                        {
                            UniqId = productId,
                            Title = product.Title ?? "",
                            TitleEn = product.TitleEn,
                            ProductId = productId,
                            ProductNumber = productNumber,
                            ParentProductId = parentProductId,
                            Sku = product.Sku,
                            Link = link,
                            CategoryId = categoryId,
                            CategoryTitle = categoryTitle,
                            WarrantyId = product.Warranty?.Id,
                            WarrantyTitle = product.Warranty?.Title,
                            Color = color,
                            IsActive = true,
                            ShopCode = shopCode
                        };
                        dbContext.SnappShopProducts.Add(snappShopProduct);
                        existingProducts[snappShopProduct.UniqId] = snappShopProduct;
                        insertCount++;
                    }
                }
                catch (Exception ex)
                {
                    string err = $"Error processing product {product.Id}: {GetAllErrorMessages(ex)}";
                    Console.WriteLine($"[Sync] {err}");
                    errorList.Add(err);
                }
            }

            await SaveChangesHandlingVariantConflictsAsync(dbContext);

            Console.WriteLine($"[Sync] Completed: {insertCount} inserted, {updateCount} updated");
        }
        catch (Exception ex)
        {
            string err = $"Error in {GetThis()}: {GetAllErrorMessages(ex)}";
            Console.WriteLine($"[Sync] {err}");
            errorList.Add(err);
            return false;
        }
        finally
        {
            dbContext?.Dispose();
        }

        if (errorList.Count > 0)
        {
            Directory.CreateDirectory(@"C:\Logs\");
            string fileName = $"{_clock.FormatTehran(_clock.TehranNow, "yyyyMMdd-HHmmss")}-sync-errors.txt";
            File.WriteAllLines(@"C:\Logs\" + fileName, errorList);
            Console.WriteLine($"[Sync] {errorList.Count} errors logged to C:\\Logs\\{fileName}");
        }

        Console.WriteLine("[Sync] Finished.");
        return true;
    }

    #endregion

    #region Helpers
    private async Task<decimal?> GetLastMarketPriceAsync(ApplicationDbContext dbContext, string? productCode)
    {
        if (string.IsNullOrWhiteSpace(productCode))
        {
            return null;
        }

        return await dbContext.ProductsPriceUpdate
            .AsNoTracking()
            .Where(p => p.ProductCode == productCode && p.IsSystemic)
            .OrderByDescending(p => p.InsertDateTime)
            .Select(p => (decimal?)p.Price)
            .FirstOrDefaultAsync(System.Threading.CancellationToken.None);
    }

    private async Task SaveChangesHandlingVariantConflictsAsync(ApplicationDbContext dbContext)
    {
        while (true)
        {
            try
            {
                await dbContext.SaveChangesAsync();
                return;
            }
            catch (DbUpdateException dbUpdateEx) when (IsSqlUniqueConstraintViolation(dbUpdateEx))
            {
                if (!await TryResolveVariantConflictsAsync(dbContext))
                {
                    throw;
                }
            }
        }
    }

    private static bool IsSqlUniqueConstraintViolation(DbUpdateException dbUpdateEx)
    {
        return dbUpdateEx.InnerException is SqlException sqlEx &&
               (sqlEx.Number == 2601 || sqlEx.Number == 2627);
    }

    private async Task<bool> TryResolveVariantConflictsAsync(ApplicationDbContext dbContext)
    {
        var addedVariantEntries = dbContext.ChangeTracker
            .Entries<VWareProductVariant>()
            .Where(e => e.State == EntityState.Added)
            .ToList();

        if (addedVariantEntries.Count == 0)
        {
            return false;
        }

        var resolvedAny = false;

        foreach (var entry in addedVariantEntries)
        {
            var variantKeyUpper = (entry.Entity.VariantKey ?? string.Empty).ToUpperInvariant();
            if (string.IsNullOrWhiteSpace(variantKeyUpper))
            {
                continue;
            }

            var existingVariant = await dbContext.VWareProductVariants
                .AsNoTracking()
                .FirstOrDefaultAsync(v =>
                    v.ProductId == entry.Entity.ProductId &&
                    (v.VariantKey ?? string.Empty).ToUpper() == variantKeyUpper);

            if (existingVariant == null)
            {
                continue;
            }

            entry.State = EntityState.Detached;
            dbContext.Entry(existingVariant).State = EntityState.Unchanged;

            if (_runVariantCache != null)
            {
                var cacheKey = (existingVariant.ProductId, variantKeyUpper);
                _runVariantCache[cacheKey] = existingVariant;
            }

            resolvedAny = true;
        }

        return resolvedAny;
    }

    private Task<string> GetSnappShopPanelTokenAsync()
    {
        // Centralized hook to fetch the panel token (currently static in settings).
        // If OTP login ever becomes mandatory again, we can wire it up here.
        return Task.FromResult(_settings.Calculator.SnappShop.Token);
    }

    private Task<string> GetSnappShopAutomationTokenAsync()
    {
        // Centralized place to fetch automation token in case we later switch to a
        // refreshable secret or login flow.
        return Task.FromResult(_settings.Calculator.SnappShop.TokenApi);
    }

    private long RoundPriceCeiling(decimal price, long nearest)
    {
        return (long)(Math.Ceiling(price / nearest) * nearest);
    }

    private static string NormalizeSnappShopLink(string? link)
    {
        if (string.IsNullOrWhiteSpace(link))
            return string.Empty;

        var url = link.Trim();

        // حذف query string
        int qIndex = url.IndexOf('?', StringComparison.Ordinal);
        if (qIndex >= 0)
            url = url[..qIndex];

        // حذف دامین
        url = url
            .Replace("https://snappshop.ir", "", StringComparison.OrdinalIgnoreCase)
            .Replace("http://snappshop.ir", "", StringComparison.OrdinalIgnoreCase);

        // حذف اسلش انتهایی
        url = url.Trim().TrimEnd('/');

        return url;
    }

    private static string NormalizeForComparison(string? value)
    {
        return string.IsNullOrWhiteSpace(value) ? string.Empty : value.Trim();
    }

    private static string NormalizeVariantPart(string? value)
    {
        return string.IsNullOrWhiteSpace(value) ? "unknown" : value.Trim();
    }

    private static string BuildVariantKey(string colorKey, int? warrantyMonths)
    {
        var warrantyText = warrantyMonths.HasValue ? warrantyMonths.Value.ToString() : "none";
        return $"{colorKey.ToLowerInvariant()}|{warrantyText}";
    }

    private static int? ExtractWarrantyMonths(string? warranty)
    {
        if (string.IsNullOrWhiteSpace(warranty))
        {
            return null;
        }

        var normalized = warranty.PersianToEnglish();
        var match = WarrantyMonthsRegex.Match(normalized);
        if (match.Success && int.TryParse(match.Value, out var months) && months > 0)
        {
            return months;
        }

        return null;
    }

    private static string GetShopCacheKey(string link)
    {
        return $"{link.Trim().ToLowerInvariant()}{ShopCacheKeySuffix}";
    }

    private Domains.Enums.Shop? GetShopFromCache(string link)
    {
        if (string.IsNullOrWhiteSpace(link))
        {
            return null;
        }

        var normalizedLink = link.UrlCorrection();
        if (string.IsNullOrWhiteSpace(normalizedLink))
        {
            return null;
        }

        return _cache.Get<Domains.Enums.Shop>(GetShopCacheKey(normalizedLink));
    }

    private string NormalizeVendorKeyForStorage(string? vendorKey)
    {
        return string.IsNullOrWhiteSpace(vendorKey) ? string.Empty : vendorKey.Trim();
    }

    private async Task<VWareProductVariant?> ResolveVariantForProductAsync(ApplicationDbContext dbContext, Domains.Product? product)
    {
        if (product == null)
        {
            return null;
        }

        return await ResolveOrCreateVariantAsync(
            dbContext,
            _settings.VendorKey,
            product.Name,
            product.Brand,
            product.Category,
            product.Color,
            product.Warranty);
    }

    private async Task<VWareProductVariant?> ResolveOrCreateVariantAsync(
        ApplicationDbContext dbContext,
        string? vendorKey,
        string? title,
        string? brand,
        string? category,
        string? color,
        string? warranty)
    {
        var normalizedVendorKey = NormalizeForComparison(vendorKey);
        var normalizedTitle = NormalizeForComparison(title);
        var normalizedBrand = NormalizeForComparison(brand);
        var normalizedCategory = NormalizeForComparison(category);
        var normalizedColor = NormalizeVariantPart(color);
        var warrantyMonths = ExtractWarrantyMonths(warranty);
        var variantKey = BuildVariantKey(normalizedColor, warrantyMonths);
        var normalizedVendorKeyUpper = normalizedVendorKey.ToUpperInvariant();
        var normalizedTitleUpper = normalizedTitle.ToUpperInvariant();
        var normalizedBrandUpper = normalizedBrand.ToUpperInvariant();
        var normalizedCategoryUpper = normalizedCategory.ToUpperInvariant();
        var normalizedVariantKeyUpper = variantKey.ToUpperInvariant();

        var existingProduct = await dbContext.VWareProducts
            .FirstOrDefaultAsync(p =>
                (p.VendorKey ?? string.Empty).ToUpper() == normalizedVendorKeyUpper &&
                (p.Title ?? string.Empty).ToUpper() == normalizedTitleUpper &&
                (p.Brand ?? string.Empty).ToUpper() == normalizedBrandUpper &&
                (p.CategoryKey ?? string.Empty).ToUpper() == normalizedCategoryUpper);

        var matchedProduct = existingProduct != null;
        if (existingProduct == null)
        {
            existingProduct = new VWareProduct
            {
                VendorKey = NormalizeVendorKeyForStorage(vendorKey),
                Title = normalizedTitle,
                Brand = normalizedBrand,
                CategoryKey = normalizedCategory,
                IsActive = true
            };
            dbContext.VWareProducts.Add(existingProduct);
            _logger.Information(
                "{Method}: Created canonical product. Title={Title}, Brand={Brand}, Category={Category}, VendorKey={VendorKey}",
                GetThis(),
                normalizedTitle,
                normalizedBrand,
                normalizedCategory,
                vendorKey);
        }

        var variantCacheKey = (existingProduct.Id, normalizedVariantKeyUpper);
        if (_runVariantCache != null && _runVariantCache.TryGetValue(variantCacheKey, out var cachedVariant))
        {
            return cachedVariant;
        }

        var trackedVariant = dbContext.VWareProductVariants.Local.FirstOrDefault(v =>
            v.ProductId == existingProduct.Id &&
            string.Equals((v.VariantKey ?? string.Empty).ToUpperInvariant(), normalizedVariantKeyUpper, StringComparison.Ordinal));

        if (trackedVariant != null)
        {
            if (_runVariantCache != null)
            {
                _runVariantCache[variantCacheKey] = trackedVariant;
            }

            return trackedVariant;
        }

        var existingVariant = await dbContext.VWareProductVariants
            .FirstOrDefaultAsync(v =>
                v.ProductId == existingProduct.Id &&
                (v.VariantKey ?? string.Empty).ToUpper() == normalizedVariantKeyUpper);

        var matchedVariant = existingVariant != null;

        if (!matchedVariant)
        {
            existingVariant = new VWareProductVariant
            {
                ProductId = existingProduct.Id,
                Product = existingProduct,
                ColorKey = normalizedColor,
                VariantKey = variantKey,
                WarrantyMonths = warrantyMonths,
                IsActive = true
            };
            dbContext.VWareProductVariants.Add(existingVariant);
            _logger.Information(
                "{Method}: Created canonical variant. ProductId={ProductId}, VariantKey={VariantKey}",
                GetThis(),
                existingProduct.Id,
                variantKey);
        }

        if (_runVariantCache != null)
        {
            _runVariantCache[variantCacheKey] = existingVariant;
        }

        _logger.Debug(
            "{Method}: Canonical product resolved [{ProductAction}] and variant resolved [{VariantAction}] for VendorKey={VendorKey}, Title={Title}, Brand={Brand}, Category={Category}, VariantKey={VariantKey}",
            GetThis(),
            matchedProduct ? "matched" : "created",
            matchedVariant ? "matched" : "created",
            normalizedVendorKey,
            normalizedTitle,
            normalizedBrand,
            normalizedCategory,
            variantKey);

        return existingVariant;
    }

    private static List<SupplierCandidate> BuildSupplierCandidates(
        Dictionary<Domains.Enums.Shop, PriceModel?> priceList,
        HashSet<Domains.Enums.Shop> filteredShops,
        Guid crawlerRunId)
    {
        var candidates = new List<SupplierCandidate>();

        if (priceList == null || filteredShops == null)
        {
            return candidates;
        }

        foreach (var kv in priceList)
        {
            if (!filteredShops.Contains(kv.Key) || kv.Value == null)
            {
                continue;
            }

            var candidate = CreateSupplierCandidate(kv.Key, kv.Value, crawlerRunId);
            if (candidate != null)
            {
                candidates.Add(candidate);
            }
        }

        return candidates;
    }

    private static SupplierCandidate? CreateSupplierCandidate(
        Domains.Enums.Shop shop,
        PriceModel priceModel,
        Guid crawlerRunId)
    {
        var rawLink = priceModel.ProductLink?.Trim();
        if (string.IsNullOrWhiteSpace(rawLink))
        {
            return null;
        }

        var normalizedLink = rawLink.UrlCorrection();
        if (string.IsNullOrWhiteSpace(normalizedLink))
        {
            return null;
        }

        return new SupplierCandidate(
            shop,
            priceModel.ProductSeller?.Trim() ?? string.Empty,
            normalizedLink,
            priceModel.ProductColor ?? string.Empty,
            priceModel.ProductWarranty ?? string.Empty,
            (decimal)priceModel.ProductPrice,
            priceModel.PriceWithDiscount,
            priceModel.CanGetBox,
            priceModel.IsInBox,
            crawlerRunId);
    }

    private SupplierOffer PersistSupplierOffer(
        ApplicationDbContext dbContext,
        Guid variantId,
        string vendorKey,
        SupplierCandidate candidate,
        IDictionary<string, SupplierOffer> cache)
    {
        var key = BuildSupplierOfferKey(variantId, candidate);
        if (cache.TryGetValue(key, out var existing))
        {
            return existing;
        }

        var offer = new SupplierOffer
        {
            VendorKey = vendorKey,
            VWareProductVariantId = variantId,
            Shop = candidate.Shop,
            Seller = candidate.Seller,
            Link = candidate.Link,
            ColorRaw = candidate.ColorRaw,
            WarrantyRaw = candidate.WarrantyRaw,
            Price = candidate.Price,
            PriceWithDiscount = candidate.PriceWithDiscount,
            CanGetBox = candidate.CanGetBox,
            IsInBox = candidate.IsInBox,
            CrawlerRunId = candidate.CrawlerRunId
        };

        dbContext.SupplierOffers.Add(offer);
        cache[key] = offer;
        return offer;
    }

    private static string BuildSupplierOfferKey(Guid variantId, SupplierCandidate candidate)
    {
        var priceKey = candidate.Price.ToString(CultureInfo.InvariantCulture);
        var discountKey = candidate.PriceWithDiscount.HasValue
            ? candidate.PriceWithDiscount.Value.ToString(CultureInfo.InvariantCulture)
            : "null";

        return $"{variantId}_{candidate.Shop}_{candidate.Link}_{candidate.ColorRaw}_{candidate.WarrantyRaw}_{priceKey}_{discountKey}";
    }

    private sealed record SupplierCandidate(
        Domains.Enums.Shop Shop,
        string Seller,
        string Link,
        string ColorRaw,
        string WarrantyRaw,
        decimal Price,
        decimal? PriceWithDiscount,
        bool CanGetBox,
        bool IsInBox,
        Guid CrawlerRunId);

    #endregion

    private async Task<Crawler.Models.Shops.SnappShopModel?> FetchSnappShopModelAsync(string url, int maxRetries = 3)
    {
        if (string.IsNullOrWhiteSpace(url)) return null;

        var urlInfo = url.Split('/').ToList();
        string? productId = urlInfo.FirstOrDefault(q => q.Contains("snp"));
        if (productId == null) return null;

        productId = productId.Replace("snp-", "").Trim();
        var lat = "35.7035288";
        var lng = "51.4288843";
        string apiUrl = $"https://apix.snappshop.ir/products/v2/{productId}?lat={lat}&lng={lng}";

        for (int attempt = 0; attempt <= maxRetries; attempt++)
        {
            try
            {
                using var client = new HttpClient();
                var request = new HttpRequestMessage(HttpMethod.Get, apiUrl);
                request.Headers.Add("x-origin", "https://snappshop.ir");
                request.Headers.Add("origin", "https://snappshop.ir");
                request.Headers.Add("priority", "u=1, i");
                request.Headers.Add("referer", "https://snappshop.ir/");

                var response = await client.SendAsync(request);

                // Handle rate limiting with exponential backoff
                if ((int)response.StatusCode == 429)
                {
                    if (attempt < maxRetries)
                    {
                        var backoffMs = (int)Math.Pow(2, attempt + 1) * 1000; // 2s, 4s, 8s
                        _logger.Information("{Method}: Rate limited on {Url}, waiting {BackoffMs}ms before retry {Attempt}/{MaxRetries}",
                            GetThis(), url, backoffMs, attempt + 1, maxRetries);
                        await Task.Delay(backoffMs);
                        continue;
                    }
                    _logger.Warning("{Method}: FetchSnappShopModelAsync failed for {Url}: Rate limited after {MaxRetries} retries", GetThis(), url, maxRetries);
                    return null;
                }

                response.EnsureSuccessStatusCode();
                var responseBody = await response.Content.ReadAsStringAsync();
                var model = JsonConvert.DeserializeObject<Crawler.Models.Shops.SnappShopModel>(responseBody);
                return model;
            }
            catch (HttpRequestException ex) when (ex.Message.Contains("429"))
            {
                if (attempt < maxRetries)
                {
                    var backoffMs = (int)Math.Pow(2, attempt + 1) * 1000;
                    _logger.Information("{Method}: Rate limited (exception) on {Url}, waiting {BackoffMs}ms before retry {Attempt}/{MaxRetries}",
                        GetThis(), url, backoffMs, attempt + 1, maxRetries);
                    await Task.Delay(backoffMs);
                    continue;
                }
                _logger.Warning("{Method}: FetchSnappShopModelAsync failed for {Url}: {Message}", GetThis(), url, ex.Message);
            }
            catch (Exception ex)
            {
                _logger.Warning("{Method}: FetchSnappShopModelAsync failed for {Url}: {Message}", GetThis(), url, ex.Message);
                break;
            }
        }
        return null;
    }
}
