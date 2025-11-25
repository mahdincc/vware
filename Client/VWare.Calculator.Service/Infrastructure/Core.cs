using Calculator;
using Crawler.Core;
using Domains.Enums;
using Domains.Models.Calculator;
using Domains.ViewModels;
using GiliX.Common;
using Microsoft.Extensions.Options;
using PersianDate.Standard;
using Serilog;
using VWare.Calculator.Service.Cache;
using VWare.Calculator.Service.Mapper;
using VWare.Calculator.Service.Base;
using Microsoft.EntityFrameworkCore;
using SnappShopAdmin.Services;
using SnappShopAdmin.Models;
using Domains;
using SnappShopAdmin.Enums;
using Application.Persistence;
using Domains.ViewModels.TapsiShop;
using System.Dynamic;
using System.IO;
using System.Text;
using System.Linq;
using SnappShopAdmin.Services.Automation;


namespace VWare.Calculator.Service.Infrastructure;

public class Core : BaseClass
{
    #region Fields and Variables
    private static readonly Serilog.ILogger _logger = Log.ForContext<Core>();

    private SettingsModel _settings;
    private readonly IOptionsMonitor<SettingsModel> _settingsMonitor;

    private readonly GoogleSheet _googleSheet;
    private readonly Price _price;
    private readonly CacheService _cache;
    private readonly Excel _excel;
    private readonly DbService _dbService;
    #endregion

    public Core(
        IOptionsMonitor<SettingsModel> settingsMonitor,
        GoogleSheet googleSheet,
        Price price,
        CacheService cache,
        Excel excel,
        DbService dbService)
    {
        _settingsMonitor = settingsMonitor ?? throw new ArgumentNullException(nameof(settingsMonitor));
        _settings = _settingsMonitor.CurrentValue ?? throw new InvalidOperationException("SettingsModel is not configured.");

        _googleSheet = googleSheet ?? throw new ArgumentNullException(nameof(googleSheet));
        _price = price ?? throw new ArgumentNullException(nameof(price));
        _cache = cache ?? throw new ArgumentNullException(nameof(cache));
        _excel = excel ?? throw new ArgumentNullException(nameof(excel));
        _dbService = dbService ?? throw new ArgumentNullException(nameof(dbService));
    }

    #region Main Methods
    public async Task StartAsync()
    {
        if (_settings == null)
        {
            _logger.Error("{Method}: Settings not found!", GetThis());
            return;
        }

        //// فقط برای سینک اولیه SnappShopProducts از API:
        //await SaveSnappShopProductsToDB();
        //return;

        //// فقط برای ریست استوک همه‌ی محصولات (با احتیاط زیاد):
        //await ChangeAllProductStockAsync();
        //return;

        // Override تنظیمات از روی گوگل‌شیت (یا CSV)
        if (_settings.UseGoogleSheetSettings)
        {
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

        try
        {
            List<List<object>>? dataList = null;

            // اول از CSV اگر فعال باشد
            if (_settings.GoogleSheet.UseCsv && !string.IsNullOrWhiteSpace(_settings.GoogleSheet.CsvPath))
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
                    _settings.GoogleSheet.SpreadId
                );
            }

            if (dataList == null || dataList.Count == 0)
                return;

            List<ProductList_Data> productListData = new();
            List<SnappShopProduct> snappShopProducts = new();

            var statusIndex = _settings.GoogleSheet.ColumnIndex.Status;
            var snappShopIdIndex = _settings.GoogleSheet.ColumnIndex.SnappShopId;

            List<List<object>> filteredValues = new();

            if (_settings.Calculator.Type == CalculatorType.SnappShopAdmin)
            {
                List<string> productLinkList = new();

                #region SnappShopAdmin – آماده‌سازی لیست لینک‌ها / محصولات
                string token = await GetSnappShopPanelTokenAsync();
                string shopCode = _settings.Calculator.SnappShop.ShopCode;

                if (!_settings.Calculator.SnappShop.UseTokenApi)
                {
                    // گرفتن مستقیم از SnappShop
                    InformationService informationService = new();

                    Dictionary<string, string> categories = new()
                    {
                        { "Mobile", "AqZkDJ" },
                        { "WearableGadget", "5Db1Lq" },
                        // بقیه دسته‌ها در صورت نیاز اضافه شود
                    };

                    SnappShopAdmin.Services.ProductService productService = new();

                    foreach (var categoryId in categories.Values)
                    {
                        var pList = await productService.ProductListAsync(token, shopCode, 1, categoryId: categoryId);
                        if (pList.IsSuccess && pList.Value.Data != null)
                        {
                            productListData = productListData.Concat(pList.Value.Data!).ToList();

                            // امن: TotalPages ممکن است null باشد
                            var totalPages = pList.Value.Meta.Pagination.TotalPages ?? 1;
                            if (totalPages > 1)
                            {
                                for (int i = 2; i <= totalPages; i++)
                                {
                                    pList = await productService.ProductListAsync(token, shopCode, i, categoryId: categoryId);
                                    if (pList.IsSuccess && pList.Value.Data != null)
                                    {
                                        productListData = productListData.Concat(pList.Value.Data!).ToList();
                                    }
                                    else
                                    {
                                        string msg = "ProductList not found!!!";
                                        foreach (var err in pList.Errors)
                                            msg += ", " + err;

                                        _logger.Error("{Method}: {Message}", GetThis(), msg);
                                    }
                                }
                            }
                        }
                        else
                        {
                            string msg = "ProductList not found!!!";
                            foreach (var err in pList.Errors)
                                msg += ", " + err;

                            _logger.Error("{Method}: {Message}", GetThis(), msg);
                        }
                    }
                }

                // گرفتن از DB (SnappShopProducts سینک‌شده)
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
                        productLinkList = snappShopProducts
                            .Where(p => !string.IsNullOrWhiteSpace(p.Link))
                            .Select(p => NormalizeSnappShopLink(p.Link!))
                            .Where(s => !string.IsNullOrEmpty(s))
                            .Distinct()
                            .ToList();
                    }

                    _logger.Warning("{Method}: productLinkList Count (normalized): {Count}", GetThis(), productLinkList.Count);
                }
                catch (Exception ex)
                {
                    string err = $"Error in {GetThis()} : {GetAllErrorMessages(ex)}";
                    Console.WriteLine(err);
                    _logger.Error("{Method}: {Message}", GetThis(), err);
                }
                finally
                {
                    dbContext?.Dispose();
                }
                #endregion

                var snappShopLink = _settings.GoogleSheet.ColumnIndex.SnappShopLink;

                if (!_settings.Calculator.SnappShop.UseTokenApi)
                {
                    // وقتی از API خود SnappShop می‌گیریم، لینک CSV باید با URLهای لیست محصولات مچ شود
                    filteredValues = dataList
                        .Skip(1)
                        .Where(q =>
                            q != null &&
                            q.Count > Math.Max(snappShopLink, statusIndex) &&
                            !string.IsNullOrWhiteSpace(q[snappShopLink]?.ToString()) &&
                            q[statusIndex]?.ToString()?.Trim().ToLower() == "ok" &&
                            productLinkList.Contains(
                                NormalizeSnappShopLink(q[snappShopLink]?.ToString())
                            )
                        )
                        .ToList();
                }
                else
                {
                    // در حالت UseTokenApi لینک CSV را با DB در اینجا فیلتر نمی‌کنیم
                    // فیلتر کامل داخل RunSnappShopAdminAsync انجام می‌شود
                    filteredValues = dataList
                        .Skip(1)
                        .Where(q =>
                            q != null &&
                            q.Count > Math.Max(snappShopLink, statusIndex) &&
                            !string.IsNullOrWhiteSpace(q[snappShopLink]?.ToString()) &&
                            q[statusIndex]?.ToString()?.Trim().ToLower() == "ok"
                        )
                        .ToList();
                }

                _logger.Warning("{Method}: filteredValues Count after SnappShopAdmin filter: {Count}",
                    GetThis(), filteredValues.Count);
            }
            else
            {
                // سناریوهای دیگر غیر SnappShopAdmin
                filteredValues = dataList
                    .Skip(1)
                    .Where(q =>
                        q != null &&
                        q.Count > Math.Max(snappShopIdIndex, statusIndex) &&
                        !string.IsNullOrEmpty(q[snappShopIdIndex]?.ToString()?.Trim()) &&
                        !q[snappShopIdIndex]!.ToString()!.ToLower().Contains("#n/a") &&
                        q[statusIndex]!.ToString()!.ToLower().Trim().Equals("ok")
                    )
                    .ToList();
            }

            if (!_settings.UseDB)
            {
                if (_settings.UseCacheFile)
                {
                    if (!_cache.LoadCacheFromFile<List<ProductShopViewModel>>(
                        @"D:\MyProjects\Viravin\Client\VWare.Calculator.Service\bin\Debug\net9.0\cache-files\cache_1404-05-10_18-09-07.json"))
                    {
                        await FillingCacheAsync(filteredValues);
                    }
                }
                else
                {
                    await FillingCacheAsync(filteredValues);
                }
            }

            switch (_settings.Calculator.Type)
            {
                case CalculatorType.QaMode:
                    await RunQaModeAsync(filteredValues);
                    break;

                case CalculatorType.QaModeWithCalculate:
                    await RunQaModeWithCalculateAsync(filteredValues);
                    break;

                case CalculatorType.SnappShopBox:
                    await RunBoxCalculatorAsync(filteredValues);
                    break;

                case CalculatorType.AllSite:
                    await RunAllSiteAsync(filteredValues);
                    break;

                case CalculatorType.SnappShopAdmin:
                    await RunSnappShopAdminAsync(filteredValues, productListData, snappShopProducts);
                    break;

                case CalculatorType.SnappShopFinal:
                    await RunCalculatorAsync(filteredValues);
                    break;

                case CalculatorType.OnlyData:
                default:
                    return;
            }
        }
        catch (Exception ex)
        {
            var msg = ex.Message;
            if (ex.InnerException != null && !string.IsNullOrEmpty(ex.InnerException.Message))
                msg += $", Inner: {ex.InnerException.Message}";

            _logger.Error("{Method}: {Message}", GetThis(), msg);
        }
    }

    public async Task<bool> FillingCacheAsync(List<List<object>> filteredValues)
    {
        _cache.ClearAll();
        bool result = false;

        DateTime StartDate = DateTime.Now;

        Console.WriteLine();
        Console.WriteLine($"Start of Finding All Data at {StartDate.ToFa("yyyy-MM-dd")} {StartDate:HH:mm:ss}");
        Console.WriteLine();

        async Task<bool> CompleteAndReturnAsync(bool value)
        {
            DateTime EndDate = DateTime.Now;
            var taskDuration = EndDate - StartDate;

            string cacheFile = $"cache_{EndDate.ToFa("yyyy-MM-dd")}_{EndDate:HH-mm-ss}.json";
            _cache.SaveCacheToFile(cacheFile);

            _logger.Warning(
                "End of Finding All Data at {Date} {Time} (Duration: {Duration})",
                EndDate.ToFa("yyyy-MM-dd"),
                EndDate.ToString("HH:mm:ss"),
                taskDuration);

            Console.WriteLine();
            Console.WriteLine($"End of Finding All Data at {EndDate.ToFa("yyyy-MM-dd")} {EndDate:HH:mm:ss} (Duration: {taskDuration})");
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

                if (!ShopMappings(_settings).TryGetValue(shop, out var mapping))
                    continue;

                ShopCreator? shopCreator = mapping.shopCreator;
                int columnLinkIndex = mapping.linkIndex;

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
            DateTime dt = DateTime.Now;

            dbContext.Crawlers
                .Where(current => current.IsActive)
                .ExecuteUpdate(setters => setters.SetProperty(property => property.IsActive, false));

            Domains.Crawler crawler = new()
            {
                IsActive = true,
                IsSystemic = true,
                Title = $"{dt.ToFa("yyyy-MM-dd")} {dt:HH:mm:ss}"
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

            await dbContext.SaveChangesAsync();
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

            DateTime StartDate = DateTime.Now;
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
                        if (link != null)
                        {
                            var url = link.ToString()!.Trim().UrlCorrection();
                            tasks.Add(Task.Run(() => _price.GetAllShopDataAsync(shopCreator, url)));
                        }
                    }
                    if (tasks.Count > 0)
                    {
                        await Task.WhenAll(tasks);
                    }
                }
            }

            result = true;

            DateTime EndDate = DateTime.Now;
            var taskDuration = EndDate - StartDate;
            _logger.Warning("Crawling ({Count} links) on {Shop} (Method: {Method}) (Duration: {Duration})",
                totalTasks, shopName, shopCreator.Options!.Method, taskDuration);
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

    private async Task<bool> SaveDataToDbAsync()
    {
        bool result = false;
        DateTime dt = DateTime.Now;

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
                    Title = $"{dt.ToFa("yyyy-MM-dd")} {dt:HH:mm:ss}"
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
                    }
                }

                await dbContext.SaveChangesAsync();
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

    private async Task<bool> RunCalculatorAsync(List<List<object>> filteredValues)
    {
        DateTime StartDate = DateTime.Now;
        bool result = false;

        try
        {
            List<SnappShopExcelModel> excelList = new();

            foreach (var data in filteredValues)
            {
                Dictionary<Domains.Enums.Shop, PriceModel?>? priceList =
                    await _price.GetPriceListFromCacheAsync(data);

                if (priceList == null)
                    continue;

                Dictionary<Domains.Enums.Shop, string> productLinks = new();
                foreach (KeyValuePair<Domains.Enums.Shop, PriceModel?> entry in priceList)
                {
                    productLinks.Add(entry.Key, (entry.Value != null) ? entry.Value.ProductLink : "");
                }

                EnginePriceModel? enginePric = new Engine().CalculateSnappShopPrice(priceList, _settings);
                if (enginePric == null)
                    continue;

                long price = 0;
                long priceAfterDiscount = 0;
                int active = 0;

                var newPrice = enginePric.SellingPrice * (1 + (_settings.Calculator.DiscountPercentage / 100));
                if (_settings.Calculator.SnappShop.PriceBalanceUnit != null)
                {
                    decimal priceBalanceUnit = (decimal)_settings.Calculator.SnappShop.PriceBalanceUnit;
                    switch (_settings.Calculator.SnappShop.PriceBalanceType)
                    {
                        case PriceBalanceType.Minus:
                            newPrice = newPrice - priceBalanceUnit;
                            break;
                        case PriceBalanceType.Sum:
                            newPrice = newPrice + priceBalanceUnit;
                            break;
                    }
                }
                else if (_settings.Calculator.SnappShop.PriceBalancePercentage > 0)
                {
                    switch (_settings.Calculator.SnappShop.PriceBalanceType)
                    {
                        case PriceBalanceType.Minus:
                            newPrice = newPrice - (newPrice * (_settings.Calculator.SnappShop.PriceBalancePercentage / 100));
                            break;
                        case PriceBalanceType.Sum:
                            newPrice = newPrice * (1 + (_settings.Calculator.SnappShop.PriceBalancePercentage / 100));
                            break;
                    }
                }

                priceAfterDiscount = RoundPrice(newPrice, _settings.Calculator.RoundPriceRatio);

                if (priceAfterDiscount > 0)
                {
                    var discountPercentage = 1 + (_settings.Calculator.DiscountPercentage / 100);
                    price = RoundPrice((priceAfterDiscount * discountPercentage), _settings.Calculator.RoundPriceRatio);
                    active = 1;
                }

                string productName;
                if (priceList.ContainsKey(Domains.Enums.Shop.SnappShop))
                {
                    var prd = priceList[Domains.Enums.Shop.SnappShop];
                    if (prd != null && !string.IsNullOrWhiteSpace(prd.ProductName))
                        productName = $"{prd.ProductName} {prd.ProductColor} {prd.ProductWarranty}";
                    else
                        productName = data[_settings.GoogleSheet.ColumnIndex.SnappShopProductName]
                            .ToString()
                            .Replace("\r", "")
                            .Replace("\n", "")
                            .Trim();
                }
                else
                {
                    productName = data[_settings.GoogleSheet.ColumnIndex.SnappShopProductName]
                        .ToString()
                        .Replace("\r", "")
                        .Replace("\n", "")
                        .Trim();
                }

                int productCode = 0;
                var productCodeRaw = data[_settings.GoogleSheet.ColumnIndex.SnappShopProductCode]?
                    .ToString()?
                    .Replace(",", "")
                    .Trim();

                if (!string.IsNullOrEmpty(productCodeRaw))
                    int.TryParse(productCodeRaw, out productCode);

                SnappShopExcelModel excel = new()
                {
                    Id = data[_settings.GoogleSheet.ColumnIndex.SnappShopId]?.ToString(),
                    ProductTitle = productName,
                    SellerCode = "",
                    ProductCode = productCode,
                    Active = active,
                    DeliveryPeriodToWarehouseDay = _settings.Calculator.SnappShop.DeliveryPeriodToWarehouseDay,
                    PossibilityExpressDelivery = _settings.Calculator.SnappShop.PossibilityExpressDelivery,
                    Price = price,
                    LowestPrice = null,
                    StoreInventory = _settings.Calculator.StockQuantity,
                    WarehouseStock = 0,
                    HasDiscount = 1,
                    PriceAfterDiscount = priceAfterDiscount,
                    AvailableOnDiscount = _settings.Calculator.StockQuantity,
                    DiscountStartDate = $"{DateTime.Now.ToFa("yyyy")}/{DateTime.Now.ToFa("MM")}/01",
                    DiscountStartTime = "00:01",
                    DiscountEndDate = $"{DateTime.Now.ToFa("yyyy")}/{DateTime.Now.ToFa("MM")}/{_settings.LastMonthDay}",
                    DiscountEndTime = "23:59",
                    Checksum = data[_settings.GoogleSheet.ColumnIndex.SnappShopChecksum].ToString()
                };

                excelList.Add(excel);
            }

            if (excelList.Count > 0)
            {
                string sheetTitle = $"{DateTime.Now.ToFa("yyyy-MM-dd")}_{DateTime.Now:HH-mm-ss}";
                var body = SnappShopPriceExcelMapper.MapToRangeData(excelList, true);
                string sheetSpreadId = _settings.Calculator.SnappShop.SpreadId;
                result = await SendDataToGoogleSheetAsync(sheetSpreadId, sheetTitle, body);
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

        DateTime EndDate = DateTime.Now;
        var taskDuration = EndDate - StartDate;
        _logger.Warning("RunCalculatorAsync (Duration: {Duration})", taskDuration);

        return result;
    }

    private async Task<bool> SendDataToGoogleSheetAsync(string sheetSpreadId, string sheetTitle, IList<IList<object>> body)
    {
        bool result = false;
        try
        {
            string sheetRange = _settings.GoogleSheet.ColumnRange;

            bool isSheetCreated = await _googleSheet.CreateNewGoogleSheetAsync(sheetTitle, sheetSpreadId);

            if (isSheetCreated)
            {
                result = await _googleSheet.WriteBatchGoogleSheetDataAsync(sheetTitle, sheetRange, sheetSpreadId, body);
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

        return result;
    }

    #endregion

    #region QA Modes

    private async Task<bool> RunQaModeAsync(List<List<object>> filteredValues)
    {
        DateTime StartDate = DateTime.Now;
        bool result = false;

        try
        {
            List<QaExcelModel> excelList = new();

            foreach (var data in filteredValues)
            {
                string mainColor = data[_settings.GoogleSheet.ColumnIndex.SnappShopColor].ToString().Trim();
                QaExcelModel excel = new()
                {
                    SnappShopID = data[_settings.GoogleSheet.ColumnIndex.SnappShopId].ToString().Trim(),
                    SnappShopName = data[_settings.GoogleSheet.ColumnIndex.SnappShopProductName]
                        .ToString()
                        .Replace("\r", "")
                        .Replace("\n", "")
                        .Trim(),
                    SnappShopColor = mainColor
                };

                #region SnappShop
                string color = data[_settings.GoogleSheet.ColumnIndex.SnappShopColor].ToString().Trim();
                excel.SnappShopLink = data[_settings.GoogleSheet.ColumnIndex.SnappShopLink].ToString().Trim().UrlCorrection();
                if (excel.SnappShopLink != null)
                {
                    List<ProductShopViewModel> productList = _cache.Get<List<ProductShopViewModel>>(excel.SnappShopLink);
                    if (productList != null && productList.Count > 0)
                    {
                        var exList = productList.Where(q => q.DeliveryType.Equals("اکسپرس") && q.Color.Contains(color)).ToList();
                        excel.SnappShopExpressPrice = _price.GetLowestPrice(exList);

                        var nlList = productList.Where(q => q.DeliveryType.Equals("عادی") && q.Color.Contains(color)).ToList();
                        excel.SnappShopNormalPrice = _price.GetLowestPrice(nlList);

                        var exNlList = productList.Where(q => q.DeliveryType.Equals("اکسپرس - عادی") && q.Color.Contains(color)).ToList();
                        excel.SnappShopExNlPrice = _price.GetLowestPrice(exNlList);
                    }
                }
                #endregion

                #region Mobile140
                excel.Mobile140Link = data[_settings.GoogleSheet.ColumnIndex.Mobile140Link].ToString().Trim().UrlCorrection();
                string color140 = data[_settings.GoogleSheet.ColumnIndex.Mobile140Color].ToString().Trim();
                if (string.IsNullOrEmpty(color140) || color140 == "-" || color140 == "_")
                    color140 = mainColor;

                if (!string.IsNullOrEmpty(color140) && color140 != "-" && color140 != "_" && excel.Mobile140Link != null)
                {
                    List<ProductShopViewModel> productList = _cache.Get<List<ProductShopViewModel>>(excel.Mobile140Link);
                    if (productList != null && productList.Count > 0)
                    {
                        var mobile140PriceList = productList.Where(q => q.Color.Contains(color140)).ToList();
                        excel.Mobile140Price = _price.GetLowestPrice(mobile140PriceList);
                    }
                }
                #endregion

                #region GooshiShop
                excel.GooshiShopLink = data[_settings.GoogleSheet.ColumnIndex.GooshiShopLink].ToString().Trim().UrlCorrection();
                string colorGs = data[_settings.GoogleSheet.ColumnIndex.GooshiShopColor].ToString().Trim();
                if (string.IsNullOrEmpty(colorGs) || colorGs == "-" || colorGs == "_")
                    colorGs = mainColor;

                if (!string.IsNullOrEmpty(colorGs) && colorGs != "-" && colorGs != "_" && excel.GooshiShopLink != null)
                {
                    List<ProductShopViewModel> productList = _cache.Get<List<ProductShopViewModel>>(excel.GooshiShopLink);
                    if (productList != null && productList.Count > 0)
                    {
                        var gooshiShopPriceList = productList.Where(q => q.Color.Contains(colorGs)).ToList();
                        excel.GooshiShopPrice = _price.GetLowestPrice(gooshiShopPriceList);
                    }
                }
                #endregion

                #region Lipak
                excel.LipakLink = data[_settings.GoogleSheet.ColumnIndex.LipakLink].ToString().Trim().UrlCorrection();
                string colorLp = data[_settings.GoogleSheet.ColumnIndex.LipakColor].ToString().Trim();
                if (string.IsNullOrEmpty(colorLp) || colorLp == "-" || colorLp == "_")
                    colorLp = mainColor;

                if (!string.IsNullOrEmpty(colorLp) && colorLp != "-" && colorLp != "_" && excel.LipakLink != null)
                {
                    List<ProductShopViewModel> productList = _cache.Get<List<ProductShopViewModel>>(excel.LipakLink);
                    if (productList != null && productList.Count > 0)
                    {
                        var lipakPriceList = productList.Where(q => q.Color.Contains(colorLp)).ToList();
                        excel.LipakPrice = _price.GetLowestPrice(lipakPriceList);
                    }
                }
                #endregion

                excelList.Add(excel);
            }

            if (excelList.Count > 0)
            {
                string sheetTitle = $"QA_{DateTime.Now.ToFa("yyyy-MM-dd")}_{DateTime.Now:HH-mm-ss}";
                var body = QaMapper.MapToRangeData(excelList, true);
                string sheetSpreadId = _settings.Calculator.SnappShop.SpreadId;
                result = await SendDataToGoogleSheetAsync(sheetSpreadId, sheetTitle, body);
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

        DateTime EndDate = DateTime.Now;
        var taskDuration = EndDate - StartDate;
        _logger.Warning("RunQaModeAsync (Duration: {Duration})", taskDuration);

        return result;
    }

    /// <summary>
    /// QA + Calculate همزمان. فعلاً QA و محاسبه قیمت را پشت سر هم اجرا می‌کند.
    /// </summary>
    private async Task<bool> RunQaModeWithCalculateAsync(List<List<object>> filteredValues)
    {
        var qaResult = await RunQaModeAsync(filteredValues);
        var calcResult = await RunCalculatorAsync(filteredValues);
        return qaResult && calcResult;
    }

    /// <summary>
    /// حالت Box. فعلاً به‌عنوان fallback از RunCalculatorAsync استفاده می‌کند.
    /// اگر بعداً منطق اختصاصی خواستی، همین متد را تغییر می‌دهیم.
    /// </summary>
    private async Task<bool> RunBoxCalculatorAsync(List<List<object>> filteredValues)
    {
        _logger.Warning("{Method}: RunBoxCalculatorAsync fallback to RunCalculatorAsync.", GetThis());
        return await RunCalculatorAsync(filteredValues);
    }

    /// <summary>
    /// حالت AllSite. فعلاً فقط از RunCalculatorAsync استفاده می‌کند.
    /// </summary>
    private async Task<bool> RunAllSiteAsync(List<List<object>> filteredValues)
    {
        _logger.Warning("{Method}: RunAllSiteAsync fallback to RunCalculatorAsync.", GetThis());
        return await RunCalculatorAsync(filteredValues);
    }

    #endregion

    #region SnappShop Admin + Automation

    private async Task<bool> RunSnappShopAdminAsync(
        List<List<object>> filteredValues,
        List<ProductList_Data> productListData,
        List<SnappShopProduct> snappShopProducts)
    {
        DateTime StartDate = DateTime.Now;
        bool result = false;
        var dbContext = _dbService.DbContext();

        Console.WriteLine();
        Console.WriteLine($"Start of Run SnappShop Admin at {StartDate.ToFa("yyyy-MM-dd")} {StartDate:HH:mm:ss}");
        Console.WriteLine();

        try
        {
            int snappShopLinkIndex = _settings.GoogleSheet.ColumnIndex.SnappShopLink;
            int snappShopColorIndex = _settings.GoogleSheet.ColumnIndex.SnappShopColor;

            // ایمنی اضافه: فقط ردیف‌هایی که تعداد ستون کافی دارند برن برای SnappShopAdmin.
            // الان شیت تو ۸۰ تا ستون داره (۰ تا ۷۹). اگر بعداً ستون جدید اضافه شد، این عدد را بالا ببر.
            const int MinColumnsForSnappShopAdmin = 80;

            filteredValues = filteredValues
                .Where(row =>
                    row != null &&
                    row.Count >= MinColumnsForSnappShopAdmin &&                      // ردیف‌هایی که ستون کم دارند حذف می‌شوند
                    row.Count > Math.Max(snappShopLinkIndex, snappShopColorIndex))   // همچنان چک قبلی هم می‌ماند
                .DistinctBy(row => new
                {
                    Link = row[snappShopLinkIndex],
                    Color = row[snappShopColorIndex]
                })
                .ToList();

            if (_settings.Calculator.SnappShop.ResetStockBeforeRun)
            {
                var resetResult = await ResetSnappShopInventoryAsync(_settings.Calculator.SnappShop.ResetAlsoDisable);

                _logger.Warning(
                    "{Method}: Reset SnappShop inventory (stock=0) for {StockCount} products; disabled={DisabledCount}; success={Success}",
                    GetThis(),
                    resetResult.StockResetCount,
                    resetResult.DisabledCount,
                    resetResult.Success);

                if (!resetResult.Success)
                {
                    _logger.Warning("{Method}: Inventory reset encountered errors; continuing with pricing run.", GetThis());
                }
            }

            StartDate = DateTime.Now;

            var crawler = dbContext.Crawlers.FirstOrDefault(q => q.IsActive);
            if (crawler == null)
            {
                Console.WriteLine("Error in finding the crawler!");
                _logger.Error("{Method}: Error in finding the crawler!", GetThis());
                return false;
            }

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

            int totalTask = filteredValues.Count;
            Console.WriteLine("All Task: " + totalTask);
            int indx = 1;
            int indxUpdate = 0;

            List<ProductAutomationLUpdate_Product> ProductsUpdateList = new();
            var shopCode = _settings.Calculator.SnappShop.ShopCode;
            string token = "";
            var panelToken = await GetSnappShopPanelTokenAsync();

            foreach (var data in filteredValues)
            {
                try
                {
                    Dictionary<Domains.Enums.Shop, PriceModel?>? priceList =
                        await _price.GetPriceListFromDBAsync(data);
                    if (priceList == null)
                        continue;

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

                    var link = data[snappShopLinkIndex].ToString()!.Trim().UrlCorrection();
                    if (link.IsNullOrEmpty())
                        continue;

                    var color = data[snappShopColorIndex].ToString()!.Trim();

                    var matchedSnappProduct = FindSnappShopProduct(link, color, snappShopProducts);
                    var categoryProfile = ResolveCategoryProfile(matchedSnappProduct?.CategoryId, matchedSnappProduct?.CategoryTitle);

                    decimal? buyPriceOverride = null;
                    var supplierPrices = priceList
                        .Where(kv => kv.Key != Domains.Enums.Shop.SnappShop && kv.Value != null && kv.Value.BuyPrice > 0)
                        .Select(kv => (decimal)kv.Value!.BuyPrice)
                        .ToList();
                    if (supplierPrices.Any())
                    {
                        buyPriceOverride = supplierPrices.Min();
                        _logger.Information("{Method}: BuyPrice detected: {BuyPrice}", GetThis(), buyPriceOverride);
                    }
                    else
                    {
                        _logger.Warning("{Method}: BuyPrice not found; falling back to competitor price for floor.", GetThis());
                    }

                    EnginePriceModel? enginePric = new Engine()
                        .CalculateSnappShopPrice(priceList, _settings, extraPrice, categoryProfile, buyPriceOverride);

                    if (enginePric == null)
                        continue;

                    List<Domains.Product> productListForBox = dbContext.Products
                        .Where(q => q.Link == link && q.CrawlerId == crawler.Id)
                        .ToList();

                    var productBox = productListForBox?
                        .FirstOrDefault(q =>
                            q.IsInBox &&
                            q.Color == color &&
                            q.Seller.Trim() != _settings.ViravinNameInSnappShop);

                    if (productBox == null)
                        continue;

                    var productBoxPrice = productBox.PriceWithDiscount > 0
                        ? productBox.PriceWithDiscount
                        : productBox.Price;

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
                    var priceAfterDiscount = RoundPrice(priceGetBox, _settings.Calculator.RoundPriceRatio);

                    if (enginePric.SellingPrice > 0 && priceAfterDiscount > enginePric.SellingPrice)
                    {
                        mainPrice = priceAfterDiscount;
                        canGetBox = true;
                    }
                    else if (!_settings.Calculator.SnappShop.OnlyBoxMode && enginePric.SellingPrice > 0)
                    {
                        mainPrice = enginePric.SellingPrice;
                        canGetBox = false;
                    }

                    if (mainPrice <= 0)
                        continue;

                    dynamic? snappProduct = null;

                    if (_settings.Calculator.SnappShop.UseTokenApi)
                    {
                        var snpPrd = matchedSnappProduct ?? snappShopProducts.FirstOrDefault(q =>
                            !string.IsNullOrWhiteSpace(q.Link) &&
                            q.Link!.Contains(link.Replace("?nip", ""), StringComparison.OrdinalIgnoreCase) &&
                            q.Color == color);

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
                        var snpPrd = productListData.FirstOrDefault(q =>
                            !string.IsNullOrWhiteSpace(q.Url) &&
                            q.Url.Contains(
                                link.Replace("https://snappshop.ir", "").Replace("?nip", ""),
                                StringComparison.OrdinalIgnoreCase) &&
                            q.VariationAttributes != null &&
                            q.VariationAttributes.Any() &&
                            q.VariationAttributes.First().Value.Title == color);

                        if (snpPrd != null)
                        {
                            snappProduct = new
                            {
                                Id = snpPrd.Id,
                                ProductNumber = snpPrd.ProductNumber,
                                Sku = snpPrd.Sku
                            };
                        }
                    }

                    if (snappProduct == null)
                        continue;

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
                        price = RoundPrice((mainPrice * discountPercentage), _settings.Calculator.RoundPriceRatio);
                        specialPrice = mainPrice;
                        hasDiscount = new ProductUpdate_HasDiscount
                        {
                            Id = "yes",
                            Label = "تخفیف دارد",
                            Value = "yes"
                        };
                        specialPriceStartAt = DateTime.Now.ToString("yyyy-MM-dd 00:00:00");
                        specialPriceEndAt = DateTime.Now.AddDays(30).ToString("yyyy-MM-dd 23:59:00");
                        specialPriceStock = capacity;
                    }
                    else
                    {
                        price = mainPrice;
                        specialPrice = null;
                        hasDiscount = new ProductUpdate_HasDiscount
                        {
                            Id = "no",
                            Label = "تخفیف ندارد",
                            Value = "no"
                        };
                        specialPriceStartAt = null;
                        specialPriceEndAt = null;
                        specialPriceStock = null;
                    }

                    if (_settings.Calculator.SnappShop.UseTokenApi)
                    {
                        ProductAutomationLUpdate_Product prdUpdateModel = new()
                        {
                            Price = price,
                            Stock = stock,
                            Capacity = capacity,
                            Id = snappProduct.Id,
                            Sku = snappProduct.Sku
                        };

                        ProductsUpdateList.Add(prdUpdateModel);
                    }
                    else
                    {
                        token = panelToken;
                        SnappShopAdmin.Services.ProductService productService = new();

                        ProductUpdateModel productUpdateModel = new()
                        {
                            Price = price,
                            Stock = stock,
                            Capacity = capacity,
                            LeadTime = _settings.Calculator.SnappShop.LeadTime,
                            HasDiscount = hasDiscount,
                            HasExpressDelivery = _settings.Calculator.SnappShop.HasExpressDelivery,
                            WarehouseStock = "0",
                            SpecialPrice = specialPrice,
                            SpecialPriceStartAt = specialPriceStartAt,
                            SpecialPriceEndAt = specialPriceEndAt,
                            SpecialPriceStock = specialPriceStock,
                            Active = true,
                            PackagingHeight = 30,
                            PackagingWidth = 30,
                            PackagingWeight = 300,
                            PackagingLength = 30,
                        };

                        Result<bool> resultUpdate = await productService.ProductUpdateAsync(
                            token, shopCode, snappProduct.Id, productUpdateModel);

                        if (resultUpdate != null && resultUpdate.IsSuccess)
                        {
                            await dbContext.SaveChangesAsync();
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
            }

            if (_settings.Calculator.SnappShop.UseTokenApi && ProductsUpdateList.Count > 0)
            {
                await dbContext.SaveChangesAsync();

                ProductsUpdateList = ProductsUpdateList
                    .Where(p => !string.IsNullOrWhiteSpace(p.Id))
                    .DistinctBy(p => p.Id)
                    .ToList();

                var automationToken = await GetSnappShopAutomationTokenAsync();
                SnappShopAdmin.Services.Automation.ProductService pService = new();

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

                DateTime EndDate = DateTime.Now;
                var taskDuration2 = EndDate - StartDate;
                _logger.Warning("Calculate and Update SnappShop Admin (Duration: {Duration})", taskDuration2);

                Console.WriteLine();
                Console.WriteLine($"End of Run SnappShop Admin at {EndDate.ToFa("yyyy-MM-dd")} {EndDate:HH:mm:ss} (Duration: {taskDuration2})");
                Console.WriteLine();
                Console.WriteLine("Product Updated: " + indxUpdate);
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

        return result;
    }

    private SnappShopProduct? FindSnappShopProduct(string link, string color, List<SnappShopProduct> snappShopProducts)
    {
        if (snappShopProducts == null || snappShopProducts.Count == 0)
            return null;

        var normalizedLink = NormalizeSnappShopLink(link)?.Replace("?nip", "", StringComparison.OrdinalIgnoreCase) ?? string.Empty;
        if (string.IsNullOrWhiteSpace(normalizedLink))
            return null;

        return snappShopProducts.FirstOrDefault(q =>
            !string.IsNullOrWhiteSpace(q.Link) &&
            NormalizeSnappShopLink(q.Link!)!.Contains(normalizedLink, StringComparison.OrdinalIgnoreCase) &&
            q.Color == color);
    }

    private CategoryPricingProfile ResolveCategoryProfile(string? categoryId, string? categoryTitle)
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
            var byId = profiles.FirstOrDefault(p => p.CategoryKey.Equals(categoryId, StringComparison.OrdinalIgnoreCase));
            if (byId != null)
            {
                byId.CategoryName ??= byId.CategoryKey;
                _logger.Information("{Method}: Resolved category profile: {CategoryKey} - {CategoryName}", GetThis(), byId.CategoryKey, byId.CategoryName);
                return byId;
            }
        }

        var normalizedTitle = NormalizeCategoryTitle(categoryTitle);
        if (!string.IsNullOrWhiteSpace(normalizedTitle))
        {
            var byTitle = profiles.FirstOrDefault(p => NormalizeCategoryTitle(p.CategoryKey) == normalizedTitle || NormalizeCategoryTitle(p.CategoryName) == normalizedTitle);
            if (byTitle != null)
            {
                byTitle.CategoryName ??= byTitle.CategoryKey;
                _logger.Information("{Method}: Resolved category profile: {CategoryKey} - {CategoryName}", GetThis(), byTitle.CategoryKey, byTitle.CategoryName);
                return byTitle;
            }
        }

        defaultProfile.CategoryName ??= defaultProfile.CategoryKey;
        _logger.Warning("{Method}: Category profile not found → using DefaultProfile ({CategoryKey} - {CategoryName}). CategoryId={CategoryId}, CategoryTitle={CategoryTitle}", GetThis(), defaultProfile.CategoryKey, defaultProfile.CategoryName, categoryId, categoryTitle);
        return defaultProfile;
    }

    private static string NormalizeCategoryTitle(string? title)
    {
        return string.IsNullOrWhiteSpace(title)
            ? string.Empty
            : title.Trim().ToLowerInvariant();
    }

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

    private async Task<(bool Success, int DisabledCount)> DisableAllProductAsync()
    {
        DateTime StartDate = DateTime.Now;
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

        DateTime EndDate = DateTime.Now;
        var taskDuration = EndDate - StartDate;
        _logger.Warning("Disabled All Products (Duration: {Duration})", taskDuration);

        return (result, productIdList.Count);
    }

    private async Task<(bool Success, int AffectedCount)> ChangeAllProductStockAsync(int stock = 0)
    {
        DateTime StartDate = DateTime.Now;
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

            for (int index = 0; index < productUpdateList.Count; index += batchSize)
            {
                var puList = productUpdateList.Skip(index).Take(batchSize).ToList();
                updateList.Products = puList;

                var updateResult = await productService.ProductChangeStockAsync(
                    token, shopCode, updateList, _settings.Calculator.SnappShop.UserAgent);

                if (updateResult != null)
                {
                    if (updateResult.IsSuccess)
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
                    }
                    else
                    {
                        var msg = $"{GetThis()}: {GetAllResultErrorMessages(updateResult.Errors)}";
                        errList.Add(msg);
                    }
                }
                else
                {
                    var msg = $"{GetThis()}: Error in ProductChangeStockAsync!";
                    errList.Add(msg);
                }

                Console.WriteLine($"Set Stock for Products in batch #{(index / batchSize) + 1}");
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
        DateTime EndDate = DateTime.Now;
        var taskDuration = EndDate - StartDate;
        _logger.Warning("Changed All Products Stock (set to: {Stock}) (Duration: {Duration})", stock, taskDuration);

        return (result, affected);
    }
    #endregion

    #region SnappShopProducts Sync (Upsert)

    private async Task<bool> SaveSnappShopProductsToDB()
    {
        string token = await GetSnappShopPanelTokenAsync();
        string shopCode = _settings.Calculator.SnappShop.ShopCode;

    inja:
        Console.Write("Please enter your phone number (e.g. 09123456789):  ");
        var phoneNumber = Console.ReadLine();
        long phoneCheck = 0;
        long.TryParse(phoneNumber, out phoneCheck);
        if (phoneCheck <= 0)
        {
            Console.WriteLine();
            Console.WriteLine("Phone number must be a number!");
            goto inja;
        }

        LoginService loginService = new();
        await loginService.PreLoginAsync(phoneNumber!);

    inja2:
        Console.WriteLine();
        Console.Write("Please enter SnapShop OTP:  ");
        var otp = Console.ReadLine();
        if (otp.IsNullOrEmpty())
        {
            Console.WriteLine();
            Console.WriteLine("otp is empty!");
            goto inja2;
        }

        var data = await loginService.OtpLoginAsync(phoneNumber!, otp!);
        if (data.IsSuccess)
        {
            token = data.Value.Token;
        }
        else
        {
            string msg = GetAllResultErrorMessages(data.Errors);
            Console.WriteLine();
            Console.WriteLine(msg);
            return false;
        }

        Console.WriteLine("Start Process...");
        List<string> errorList = new();
        ApplicationDbContext? dbContext = null;
        List<ProductList_Data> productListData = new();

        Dictionary<string, object> categories = new()
        {
            { "Mobile", new { Id = "AqZkDJ", FaName = "موبایل", EnName = "Mobile" } },
            { "WearableGadget", new { Id = "5Db1Lq", FaName = "ساعت هوشمند", EnName = "Wearable Gadget" } },
            { "Headset", new { Id = "JqlK0Z", FaName = "هدفون/هندزفری", EnName = "Headset" } },
            { "Tablet", new { Id = "rg3QqA", FaName = "تبلت", EnName = "Tablet" } },
            { "SmartWristband", new { Id = "3gR3W0", FaName = "مچ‌بند هوشمند", EnName = "Smart Wristband" } },
            { "HomeGamingConsoles", new { Id = "ngywqR", FaName = "کنسول خانگی", EnName = "Home Gaming Consoles" } }
        };

        Result<ProductListModel> pList;

        try
        {
            dbContext = _dbService.DbContext();
            SnappShopAdmin.Services.ProductService productService = new();

            var allSnappShopProducts = dbContext.SnappShopProducts
                .ToList()
                .ToDictionary(p => p.UniqId, p => p);

            foreach (var category in categories.Values)
            {
                try
                {
                    var categoryId = category.GetType().GetProperty("Id")?.GetValue(category)?.ToString();
                    var categoryFaName = category.GetType().GetProperty("FaName")?.GetValue(category)?.ToString();
                    var categoryEnName = category.GetType().GetProperty("EnName")?.GetValue(category)?.ToString();

                    productListData = new List<ProductList_Data>();
                    pList = await productService.ProductListAsync(token, shopCode, 1, categoryId: categoryId);
                    if (pList.IsSuccess && pList.Value.Data != null)
                    {
                        productListData = productListData.Concat(pList.Value.Data!).ToList();

                        var totalPages = pList.Value.Meta.Pagination.TotalPages ?? 1;
                        if (totalPages > 1)
                        {
                            for (int i = 2; i <= totalPages; i++)
                            {
                                pList = await productService.ProductListAsync(token, shopCode, i, categoryId: categoryId);
                                if (pList.IsSuccess && pList.Value.Data != null)
                                {
                                    productListData = productListData.Concat(pList.Value.Data!).ToList();
                                }
                                else
                                {
                                    string err = $"Error in {GetThis()} : {GetAllResultErrorMessages(pList.Errors)}";
                                    Console.WriteLine(err);
                                    errorList.Add(err);
                                }
                            }
                        }
                    }
                    else
                    {
                        string err = $"Error in {GetThis()} : {GetAllResultErrorMessages(pList.Errors)}";
                        Console.WriteLine(err);
                        errorList.Add(err);
                    }

                    Console.WriteLine($"All Products in {categoryEnName}: {productListData.Count}");
                    int index = 1;

                    foreach (ProductList_Data product in productListData)
                    {
                        try
                        {
                            var color = product.VariationAttributes?
                                .FirstOrDefault(c => c.Attribute.SwatchType == "color")
                                ?.Value.Title;

                            if (allSnappShopProducts.TryGetValue(product.Id, out var existing))
                            {
                                existing.Title = product.Title;
                                existing.TitleEn = product.TitleEn;
                                existing.ProductId = product.ProductId;
                                existing.ProductNumber = product.ProductNumber;
                                existing.ParentProductId = product.ParentProductId;
                                existing.Sku = product.Sku; // مهم برای Automation
                                existing.Link = $"https://snappshop.ir{product.Url}";
                                existing.CategoryId = categoryId!;
                                existing.CategoryTitle = categoryFaName!;
                                existing.WarrantyId = product.Warranty?.Id;
                                existing.WarrantyTitle = product.Warranty?.Title;
                                existing.Color = color;
                                existing.IsActive = true;
                            }
                            else
                            {
                                SnappShopProduct snappShopProduct = new()
                                {
                                    UniqId = product.Id,
                                    Title = product.Title,
                                    TitleEn = product.TitleEn,
                                    ProductId = product.ProductId,
                                    ProductNumber = product.ProductNumber,
                                    ParentProductId = product.ParentProductId,
                                    Sku = product.Sku,
                                    Link = $"https://snappshop.ir{product.Url}",
                                    CategoryId = categoryId!,
                                    CategoryTitle = categoryFaName!,
                                    WarrantyId = product.Warranty?.Id,
                                    WarrantyTitle = product.Warranty?.Title,
                                    Color = color,
                                    IsActive = true
                                };
                                dbContext.SnappShopProducts.Add(snappShopProduct);
                                allSnappShopProducts[snappShopProduct.UniqId] = snappShopProduct;
                            }

                            await dbContext.SaveChangesAsync();

                            Console.WriteLine($"upsert Product # {index} - {product.Id}");
                            index++;
                        }
                        catch (Exception ex)
                        {
                            string err = $"Error in {GetThis()} : {product.Id} - {GetAllErrorMessages(ex)}";
                            Console.WriteLine(err);
                            errorList.Add(err);
                        }
                    }
                }
                catch (Exception ex)
                {
                    string err = $"Error in {GetThis()} : {GetAllErrorMessages(ex)}";
                    Console.WriteLine(err);
                    errorList.Add(err);
                }
            }
        }
        catch (Exception ex)
        {
            string err = $"Error in {GetThis()} : {GetAllErrorMessages(ex)}";
            Console.WriteLine(err);
            errorList.Add(err);
        }
        finally
        {
            dbContext?.Dispose();
        }

        if (errorList.Count > 0)
        {
            Directory.CreateDirectory(@"C:\Logs\");
            string fileName = $"{DateTime.Now:yyyyMMdd-HHmmss}-errors.txt";
            File.WriteAllLines(@"C:\Logs\" + fileName, errorList);
        }

        Console.WriteLine("Finish Process...");
        return true;
    }

    #endregion

    #region Helpers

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

    #endregion
}
