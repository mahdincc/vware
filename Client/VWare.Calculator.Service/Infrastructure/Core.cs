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

    // فیلد واقعی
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
            _logger.Error($"{GetThis()}: Settings not found!");
            return;
        }

        //// Insert Snapp Shop Products to our DB
        //await SaveSnappShopProductsToDB();
        //return;.

        //await ChangeAllProductStockAsync();
        //return;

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


        //Console.WriteLine(_settings.LastMonthDay);
        //await Task.Delay(10000);
        //Console.WriteLine(_settings.LastMonthDay);
        //return;
        try
        {
            //_cache.LoadCacheFromFile<List<ProductShopViewModel>>("D:\\MyProjects\\Viravin\\Client\\VWare.Calculator.Service\\bin\\Debug\\net9.0\\cache-files\\cache_1403-12-04_13-24-04.json");
            //var s = await SaveDataToDbAsync();

            // === OLD: فقط از گوگل شیت می‌خواند (نگه‌داشته شده برای رفرنس) ===
            //List<List<object>>? dataList = await _googleSheet.GetGoogleSheetDataAsync(_settings.GoogleSheet.Name, _settings.GoogleSheet.ColumnRange, _settings.GoogleSheet.SpreadId);
            //filteredList = filteredList.Take(20).ToList();

            // === NEW: اول از CSV (اگر فعال باشد)، در غیر این صورت از Google Sheet ===
            List<List<object>>? dataList = null;

            if (_settings.GoogleSheet.UseCsv && !string.IsNullOrWhiteSpace(_settings.GoogleSheet.CsvPath))
            {
                _logger.Information("{Method}: Loading data from CSV file. Path: {Path}", GetThis(), _settings.GoogleSheet.CsvPath);
                dataList = LoadValuesFromCsv(_settings.GoogleSheet.CsvPath);
            }
            else
            {
                _logger.Information("{Method}: Loading data from Google Sheet. Sheet: {Sheet}, SpreadId: {SpreadId}",
                    GetThis(), _settings.GoogleSheet.Name, _settings.GoogleSheet.SpreadId);

                dataList = await _googleSheet.GetGoogleSheetDataAsync(
                    _settings.GoogleSheet.Name,
                    _settings.GoogleSheet.ColumnRange,
                    _settings.GoogleSheet.SpreadId
                );
            }

            if (dataList != null && dataList.Count > 0)
            {
                List<ProductList_Data> productListData = new List<ProductList_Data>();
                List<SnappShopProduct> snappShopProducts = new List<SnappShopProduct>();

                var statusIndex = _settings.GoogleSheet.ColumnIndex.Status;
                var snappShopIdIndex = _settings.GoogleSheet.ColumnIndex.SnappShopId;

                List<List<object>> filteredValues = new();

                if (_settings.Calculator.Type == CalculatorType.SnappShopAdmin)
                {
                    List<string> productLinkList = new List<string>();

                    #region SnappShopAdmin
                    string token = _settings.Calculator.SnappShop.Token;
                    string shopCode = _settings.Calculator.SnappShop.ShopCode;

                    if (!_settings.Calculator.SnappShop.UseTokenApi)
                    {

                        // Get All Data From Snapp Shop API

                        InformationService informationService = new InformationService();

                        Dictionary<string, string> categories = new()
                        {
                            { "Mobile", "AqZkDJ" },
                            { "WearableGadget", "5Db1Lq" },
                            //{ "Headset", "JqlK0Z" },
                            //{ "Tablet", "rg3QqA" },
                            //{ "SmartWristband", "3gR3W0" },
                            //{ "HomeGamingConsoles", "ngywqR" }
                        };

                        //var categories = await informationService.GetCategoriesAsync(token, shopCode);
                        //if (categories.IsSuccess)
                        if (true)
                        {
                            //catIdMobile = categories.Value.Data.FirstOrDefault(q => q.Title.Equals("موبایل"))?.Id!;
                            //catIdWearableGadget = categories.Value.Data.FirstOrDefault(q => q.Title.Equals("ساعت هوشمند"))?.Id!;
                            //catIdHeadset = categories.Value.Data.FirstOrDefault(q => q.Title.Equals("هدفون، ایرفون، هدست و میکروفون"))?.Id!;
                            //catIdTablet = categories.Value.Data.FirstOrDefault(q => q.Title.Equals("تبلت"))?.Id!;

                            SnappShopAdmin.Services.ProductService productService = new();

                            foreach (var categoryId in categories.Values)
                            {
                                var pList = await productService.ProductListAsync(token, shopCode, 1, categoryId: categoryId);
                                if (pList.IsSuccess && pList.Value.Data != null)
                                {
                                    productListData = productListData.Concat(pList.Value.Data!).ToList();
                                    if (pList.Value.Meta.Pagination.TotalPages > 1)
                                    {
                                        for (int i = 2; i <= pList.Value.Meta.Pagination.TotalPages; i++)
                                        {
                                            pList = await productService.ProductListAsync(token, shopCode, i, categoryId: categoryId);
                                            if (pList.IsSuccess)
                                            {
                                                productListData = productListData.Concat(pList.Value.Data!).ToList();
                                            }
                                        }
                                    }
                                }
                                else
                                {
                                    string msg = "ProductList not found!!!";
                                    foreach (var err in pList.Errors)
                                    {
                                        msg += ", " + err;
                                    }
                                    _logger.Error($"{GetThis()}: {msg}");
                                }
                            }

                            productLinkList = productListData
                                .Select(p => p.Url)
                                .Distinct()
                                .ToList();
                        }
                        //else
                        //{
                        //    string msg = "Categories not found!!!";
                        //    foreach (var err in categories.Errors)
                        //    {
                        //        msg += ", " + err;
                        //    }
                        //    _logger.Error($"{GetThis()}: {msg}");
                        //    return;
                        //}
                    }
                    else
                    {
                        // Get All Data From DB
                        ApplicationDbContext? dbContext = null;
                        try
                        {
                            dbContext = _dbService.DbContext();

                            snappShopProducts = dbContext.SnappShopProducts.Where(q => q.IsActive).ToList();
                            if (snappShopProducts != null && snappShopProducts.Any())
                            {
                                productLinkList = snappShopProducts
                                                    .Select(p => p.Link)
                                                    .Distinct()
                                                    .ToList();
                            }
                        }
                        catch (Exception ex)
                        {
                            string err = $"Error in {GetThis()} : {GetAllErrorMessages(ex)}";
                            Console.WriteLine(err);
                        }
                        finally
                        {
                            if (dbContext != null)
                            {
                                dbContext.Dispose();
                            }
                        }
                    }
                    #endregion

                    if (productLinkList.Count > 0)
                    {
                        var snappShopLink = _settings.GoogleSheet.ColumnIndex.SnappShopLink;
                        if (!_settings.Calculator.SnappShop.UseTokenApi)
                        {
                            filteredValues = dataList
    .Skip(1)
    .Where(q =>
        q != null &&
        q.Count > Math.Max(snappShopLink, statusIndex) &&
        !string.IsNullOrWhiteSpace(q[snappShopLink]?.ToString()) &&
        q[statusIndex]?.ToString()?.Trim().ToLower() == "ok" &&
        productLinkList.Contains(
            q[snappShopLink].ToString()!
                .Replace("https://snappshop.ir", "")
                .Replace("?nip", "")
                .Trim()
        )
    )
    .ToList();

                        }
                        else
                        {
                            filteredValues = dataList
                                .Skip(1)
                                .Where(q =>
                                    !string.IsNullOrEmpty(q[snappShopLink].ToString()!.Trim()) &&
                                    q[statusIndex].ToString()!.ToLower().Trim().Equals("ok") &&
                                    productLinkList.Contains(q[snappShopLink].ToString()!.Replace("?nip", "").Trim())
                                    )
                                .ToList();
                        }
                    }
                }
                else
                {
                    filteredValues = dataList
                        .Skip(1)
                        .Where(q => !string.IsNullOrEmpty(q[snappShopIdIndex].ToString()!.Trim()) &&
                                    !q[snappShopIdIndex].ToString()!.ToLower().Contains("#n/a") &&
                                    q[statusIndex].ToString()!.ToLower().Trim().Equals("ok")
                              )
                        .ToList();
                }

                //filteredValues = filteredValues.Take(1).ToList();

                if (!_settings.UseDB)
                {
                    if (_settings.UseCacheFile)
                    {
                        if (!_cache.LoadCacheFromFile<List<ProductShopViewModel>>(@"D:\MyProjects\Viravin\Client\VWare.Calculator.Service\bin\Debug\net9.0\cache-files\cache_1404-05-10_18-09-07.json"))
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
                        // Only Save Data
                        return;
                }
            }
        }
        catch (Exception ex)
        {
            var msg = ex.Message;
            if (ex.InnerException != null && !string.IsNullOrEmpty(ex.InnerException.Message))
            {
                msg += $", Inner: {ex.InnerException.Message}";
            }
            _logger.Error($"{GetThis()}: {msg}");
        }
        return;
    }

    public async Task<bool> FillingCacheAsync(List<List<object>> filteredValues)
    {
        _cache.ClearAll();
        bool result = false;

        DateTime StartDate = DateTime.Now;

        Console.WriteLine();
        Console.WriteLine($"Start of Finding All Data at {StartDate.ToFa("yyyy-MM-dd")} {StartDate:HH:mm:ss}");
        Console.WriteLine();

        try
        {
            // روی همه‌ی شاپ‌ها (Shop enum) لوپ بزن
            foreach (Domains.Enums.Shop shop in Enum.GetValues<Domains.Enums.Shop>().OrderByDescending(s => (int)s))
            {
                Console.WriteLine();
                Console.WriteLine("Start Shop: " + shop);
                Console.WriteLine();

                // مپ مربوط به این شاپ را از ShopMappings بگیر
                if (!ShopMappings(_settings).TryGetValue(shop, out var mapping))
                    continue;

                ShopCreator? shopCreator = mapping.shopCreator;
                int columnLinkIndex = mapping.linkIndex;

                // اگر شاپ غیرفعال است، رد شو
                if (shopCreator == null || !shopCreator.IsActive)
                    continue;

                // جلوگیری از IndexOutOfRange:
                // فقط ردیف‌هایی که تعداد ستون‌شان از اندیس لینک بیشتر است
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

                // لینک‌ها را از ستون مربوطه بردار (Distinct و بدون خالی‌ها)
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

                // پر کردن کش برای این شاپ
                await ShopFillCacheAsync(shop, shopCreator, links);
            }

            // در نهایت، ذخیره‌ی دیتا در DB
            result = await SaveDataToDbAsync();
        }
        catch (Exception ex)
        {
            var msg = ex.Message;
            if (ex.InnerException != null && !string.IsNullOrEmpty(ex.InnerException.Message))
            {
                msg += $", Inner: {ex.InnerException.Message}";
            }

            _logger.Error("{Method}: {Message}", GetThis(), msg);
            result = false;
        }

        // محاسبه‌ی زمان اجرا
        DateTime EndDate = DateTime.Now;
        var taskDuration = EndDate - StartDate;

        // ذخیره‌ی کش در فایل
        string cacheFile = $"cache_{EndDate.ToFa("yyyy-MM-dd")}_{EndDate:HH-mm-ss}.json";
        _cache.SaveCacheToFile(cacheFile);

        _logger.Warning(
            "End of Finding All Data at {Date} {Time} (Duration: {Duration})",
            EndDate.ToFa("yyyy-MM-dd").ToString(),
            EndDate.ToString("HH:mm:ss"),
            taskDuration);

        Console.WriteLine();
        Console.WriteLine($"End of Finding All Data at {EndDate.ToFa("yyyy-MM-dd")} {EndDate:HH:mm:ss} (Duration: {taskDuration})");
        Console.WriteLine();

        return result;
    }


    private async Task<bool> ShopFillCacheAsync(Domains.Enums.Shop shop, ShopCreator shopCreator, List<object> links)
    {
        bool result = false;
        try
        {
            int totalTasks = links.Count;
            int batchSize = shopCreator.Options != null ? shopCreator.Options.BatchSizeForRunTasks : _settings.Calculator.BatchSizeForRunTasks;
            DateTime StartDate = DateTime.Now;
            var shopName = shopCreator.Name;

            var lastValues = links.Where(q => q != null && !string.IsNullOrEmpty(q.ToString()!.Replace("-", "").Replace("_", "").Trim())).ToList();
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
            _logger.Warning($"Crawling ({totalTasks} links) on {shopName} (Method: {shopCreator.Options!.Method.ToString()}) (Duration: {taskDuration})");
        }
        catch (Exception ex)
        {
            var msg = ex.Message;
            if (ex.InnerException != null && !string.IsNullOrEmpty(ex.InnerException.Message))
            {
                msg += $", Inner: {ex.InnerException.Message}";
            }
            _logger.Error($"{GetThis()}: {msg}");
            result = false;
        }

        return result;
    }

    private async Task<bool> SaveDataToDbAsync()
    {
        bool result = false;
        DateTime dt = DateTime.Now;

        //using var scope = _serviceProvider.CreateScope();
        //var dbContext = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        var dbContext = _dbService.DbContext();
        try
        {
            var allDataList = _cache.GetAll<List<ProductShopViewModel>>();
            if (allDataList != null && allDataList.Count > 0)
            {
                var affectedCrawlerRows =
                    dbContext.Crawlers
                        .Where(current => current.IsActive == true)
                        .ExecuteUpdate(setters => setters.SetProperty(property => property.IsActive, false));

                Domains.Crawler crawler = new()
                {
                    IsActive = true,
                    IsSystemic = true,
                    Title = $"{dt.ToFa("yyyy-MM-dd").ToString()} {dt.ToString("HH:mm:ss")}"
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
            {
                msg += $", Inner: {ex.InnerException.Message}";
            }
            _logger.Error($"{GetThis()}: {msg}");

            result = false;
        }
        finally
        {
            dbContext.Dispose();
        }
        return result;
    }
    #endregion

    #region Methods

    // NEW: خواندن دیتا از CSV (ساده، با Split(','))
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

            var lines = File.ReadAllLines(path, Encoding.UTF8);

            foreach (var line in lines)
            {
                if (string.IsNullOrWhiteSpace(line))
                    continue;

                // اگر بعداً ستون‌ها کاما داخل خودشان داشتند، این‌جا باید CSV Parser جدی وصل شود
                var columns = line.Split(',');

                var row = columns.Cast<object>().ToList();
                result.Add(row);
            }

            _logger.Information("{Method}: Loaded {RowCount} rows from CSV file: {Path}", GetThis(), result.Count, path);
        }
        catch (Exception ex)
        {
            var msg = ex.Message;
            if (ex.InnerException != null && !string.IsNullOrEmpty(ex.InnerException.Message))
            {
                msg += $", Inner: {ex.InnerException.Message}";
            }
            _logger.Error("{Method}: Error while reading CSV. {Message}", GetThis(), msg);
        }

        return result;
    }

    private async Task<bool> RunCalculatorAsync(List<List<object>> filteredValues)
    {
        DateTime StartDate = DateTime.Now;

        bool result = false;

        try
        {
            List<SnappShopExcelModel> excelList = new List<SnappShopExcelModel>();

            foreach (var data in filteredValues)
            {

                Dictionary<Domains.Enums.Shop, PriceModel?>? priceList = await _price.GetPriceListFromCacheAsync(data);
                if (priceList != null)
                {
                    Dictionary<Domains.Enums.Shop, string> productLinks = new Dictionary<Domains.Enums.Shop, string>();
                    foreach (KeyValuePair<Domains.Enums.Shop, PriceModel?> entry in priceList)
                    {
                        productLinks.Add(entry.Key, (entry.Value != null) ? entry.Value.ProductLink : "");
                    }

                    // Send To Calucator
                    EnginePriceModel? enginePric = new Engine().CalculateSnappShopPrice(priceList, _settings);
                    if (enginePric != null)
                    {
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

                        string productName = "";
                        if (priceList.Keys.Contains(Domains.Enums.Shop.SnappShop))
                        {
                            var product = priceList[Domains.Enums.Shop.SnappShop];
                            if (product != null && product.ProductName != null && !string.IsNullOrEmpty(product.ProductName.Trim()))
                            {
                                productName = $"{product.ProductName} {product.ProductColor} {product.ProductWarranty}";
                            }
                            else
                            {
                                productName = data[_settings.GoogleSheet.ColumnIndex.SnappShopProductName].ToString().Replace("\r", "").Replace("\n", "").Trim();
                            }
                        }
                        else
                        {
                            productName = data[_settings.GoogleSheet.ColumnIndex.SnappShopProductName].ToString().Replace("\r", "").Replace("\n", "").Trim();
                        }

                        // --- SAFE PARSE PRODUCT CODE ---
                        int productCode = 0;
                        var productCodeRaw = data[_settings.GoogleSheet.ColumnIndex.SnappShopProductCode]?
                                                .ToString()?
                                                .Replace(",", "")
                                                .Trim();

                        if (!string.IsNullOrEmpty(productCodeRaw))
                        {
                            int.TryParse(productCodeRaw, out productCode);
                        }

                        // --------------------------------

                        SnappShopExcelModel excel = new SnappShopExcelModel
                        {
                            Id = data[_settings.GoogleSheet.ColumnIndex.SnappShopId]?.ToString(),
                            ProductTitle = productName,
                            SellerCode = "",
                            ProductCode = productCode,   // << use parsed value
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
                            DiscountEndDate = $"{DateTime.Now.ToFa("yyyy")}/{DateTime.Now.ToFa("MM")}/{_settings.LastMonthDay.ToString()}",
                            DiscountEndTime = "23:59",
                            Checksum = data[_settings.GoogleSheet.ColumnIndex.SnappShopChecksum].ToString(),
                            //GooshiShopLink = productLinks[Shop.GooshiShop].UrlCorrection(),
                            //Mobile140Link = productLinks[Shop.Mobile140].UrlCorrection(),
                            //SnappShopLink = productLinks[Shop.SnappShop].UrlCorrection(),
                        };

                        excelList.Add(excel);
                    }
                }
            }

            if (excelList != null && excelList.Count > 0)
            {
                // Save to Google Sheet
                string sheetTitle = $"{DateTime.Now.ToFa("yyyy-MM-dd").ToString()}_{DateTime.Now.ToString("HH-mm-ss")}";
                var body = SnappShopPriceExcelMapper.MapToRangeData(items: excelList, withHeader: true);
                string sheetSpreadId = _settings.Calculator.SnappShop.SpreadId;
                result = await SendDataToGoogleSheetAsync(sheetSpreadId, sheetTitle, body);
            }
        }
        catch (Exception ex)
        {
            var msg = ex.Message;
            if (ex.InnerException != null && !string.IsNullOrEmpty(ex.InnerException.Message))
            {
                msg += $", Inner: {ex.InnerException.Message}";
            }
            _logger.Error($"{GetThis()}: {msg}");

            result = false;
        }

        DateTime EndDate = DateTime.Now;
        var taskDuration = EndDate - StartDate;
        _logger.Warning($"  (Duration: {taskDuration})");

        return result;
    }

    private async Task<bool> SendDataToGoogleSheetAsync(string sheetSpreadId, string sheetTitle, IList<IList<object>> body)
    {
        bool result = false;
        try
        {
            string sheetRange = _settings.GoogleSheet.ColumnRange;

            // Creatre New Sheet
            bool isSheetCreated = await _googleSheet.CreateNewGoogleSheetAsync(sheetTitle, sheetSpreadId);

            // Insert Body
            if (isSheetCreated)
            {
                //IList<IList<object>> body = SnappShopPriceExcelMapper.MapToRangeData(items: excelList, withHeader: true);
                result = await _googleSheet.WriteBatchGoogleSheetDataAsync(sheetTitle, sheetRange, sheetSpreadId, body);
            }
        }
        catch (Exception ex)
        {
            var msg = ex.Message;
            if (ex.InnerException != null && !string.IsNullOrEmpty(ex.InnerException.Message))
            {
                msg += $", Inner: {ex.InnerException.Message}";
            }
            _logger.Error($"{GetThis()}: {msg}");

            result = false;
        }

        return result;
    }

    private async Task<bool> RunQaModeAsync(List<List<object>> filteredValues)
    {
        DateTime StartDate = DateTime.Now;
        bool result = false;

        try
        {
            List<QaExcelModel> excelList = new List<QaExcelModel>();

            foreach (var data in filteredValues)
            {
                string color = "";
                string mainColor = data[_settings.GoogleSheet.ColumnIndex.SnappShopColor].ToString().Trim();
                QaExcelModel excel = new QaExcelModel();

                excel.SnappShopID = data[_settings.GoogleSheet.ColumnIndex.SnappShopId].ToString().Trim();
                excel.SnappShopName = data[_settings.GoogleSheet.ColumnIndex.SnappShopProductName].ToString().Replace("\r", "").Replace("\n", "").Trim();
                excel.SnappShopColor = mainColor;

                #region SnappShop
                color = data[_settings.GoogleSheet.ColumnIndex.SnappShopColor].ToString().Trim();
                excel.SnappShopLink = data[_settings.GoogleSheet.ColumnIndex.SnappShopLink].ToString().Trim().UrlCorrection();
                if (excel.SnappShopLink != null)
                {
                    List<ProductShopViewModel> productList = _cache.Get<List<ProductShopViewModel>>(excel.SnappShopLink);
                    if (productList != null && productList.Count > 0)
                    {
                        var snappShopExpressPriceList = productList.Where(q => q.DeliveryType.Equals("اکسپرس") && q.Color.Contains(color)).ToList();
                        excel.SnappShopExpressPrice = _price.GetLowestPrice(snappShopExpressPriceList);

                        var snappShopNormalPriceList = productList.Where(q => q.DeliveryType.Equals("عادی") && q.Color.Contains(color)).ToList();
                        excel.SnappShopNormalPrice = _price.GetLowestPrice(snappShopNormalPriceList);

                        var snappShopExNlPriceList = productList.Where(q => q.DeliveryType.Equals("اکسپرس - عادی") && q.Color.Contains(color)).ToList();
                        excel.SnappShopExNlPrice = _price.GetLowestPrice(snappShopExNlPriceList);
                    }
                }
                #endregion

                #region Mobile140
                excel.Mobile140Link = data[_settings.GoogleSheet.ColumnIndex.Mobile140Link].ToString().Trim().UrlCorrection();
                color = data[_settings.GoogleSheet.ColumnIndex.Mobile140Color].ToString().Trim();
                if (color.IsNullOrEmpty() || color == "-" || color == "_")
                {
                    color = mainColor;
                }
                if (!color.IsNullOrEmpty() && color != "-" && color != "_" && excel.Mobile140Link != null)
                {
                    List<ProductShopViewModel> productList = _cache.Get<List<ProductShopViewModel>>(excel.Mobile140Link);
                    if (productList != null && productList.Count > 0)
                    {
                        var mobile140PriceList = productList.Where(q => q.Color.Contains(color)).ToList();
                        excel.Mobile140Price = _price.GetLowestPrice(mobile140PriceList);
                    }
                }
                #endregion

                #region GooshiShop
                excel.GooshiShopLink = data[_settings.GoogleSheet.ColumnIndex.GooshiShopLink].ToString().Trim().UrlCorrection();
                color = data[_settings.GoogleSheet.ColumnIndex.GooshiShopColor].ToString().Trim();
                if (color.IsNullOrEmpty() || color == "-" || color == "_")
                {
                    color = mainColor;
                }
                if (!color.IsNullOrEmpty() && color != "-" && color != "_" && excel.GooshiShopLink != null)
                {
                    List<ProductShopViewModel> productList = _cache.Get<List<ProductShopViewModel>>(excel.GooshiShopLink);
                    if (productList != null && productList.Count > 0)
                    {
                        var gooshiShopPriceList = productList.Where(q => q.Color.Contains(color)).ToList();
                        excel.GooshiShopPrice = _price.GetLowestPrice(gooshiShopPriceList);
                    }
                }
                #endregion

                #region Lipak
                excel.LipakLink = data[_settings.GoogleSheet.ColumnIndex.LipakLink].ToString().Trim().UrlCorrection();
                color = data[_settings.GoogleSheet.ColumnIndex.LipakColor].ToString().Trim();
                if (color.IsNullOrEmpty() || color == "-" || color == "_")
                {
                    color = mainColor;
                }
                if (!color.IsNullOrEmpty() && color != "-" && color != "_" && excel.LipakLink != null)
                {
                    List<ProductShopViewModel> productList = _cache.Get<List<ProductShopViewModel>>(excel.LipakLink);
                    if (productList != null && productList.Count > 0)
                    {
                        var lipakPriceList = productList.Where(q => q.Color.Contains(color)).ToList();
                        excel.LipakPrice = _price.GetLowestPrice(lipakPriceList);
                    }
                }
                #endregion

                excelList.Add(excel);
            }

            if (excelList != null && excelList.Count > 0)
            {
                // Save to Google Sheet
                string sheetTitle = $"QA_{DateTime.Now.ToFa("yyyy-MM-dd").ToString()}_{DateTime.Now.ToString("HH-mm-ss")}";
                var body = QaMapper.MapToRangeData(items: excelList, withHeader: true);
                string sheetSpreadId = _settings.Calculator.SnappShop.SpreadId;
                result = await SendDataToGoogleSheetAsync(sheetSpreadId, sheetTitle, body);
            }
        }
        catch (Exception ex)
        {
            var msg = ex.Message;
            if (ex.InnerException != null && !string.IsNullOrEmpty(ex.InnerException.Message))
            {
                msg += $", Inner: {ex.InnerException.Message}";
            }
            _logger.Error($"{GetThis()}: {msg}");

            result = false;
        }

        DateTime EndDate = DateTime.Now;
        var taskDuration = EndDate - StartDate;
        _logger.Warning($"  (Duration: {taskDuration})");

        return result;
    }

    private async Task<bool> RunQaModeWithCalculateAsync(List<List<object>> filteredValues)
    {
        DateTime StartDate = DateTime.Now;
        bool result = false;

        try
        {
            List<QaExcelModel> excelList = new List<QaExcelModel>();
            foreach (var data in filteredValues)
            {
                string color = "";
                string mainColor = data[_settings.GoogleSheet.ColumnIndex.SnappShopColor].ToString().Trim();
                QaExcelModel excel = new QaExcelModel();

                excel.SnappShopID = data[_settings.GoogleSheet.ColumnIndex.SnappShopId].ToString().Trim();
                excel.SnappShopName = data[_settings.GoogleSheet.ColumnIndex.SnappShopProductName].ToString().Replace("\r", "").Replace("\n", "").Trim();
                excel.SnappShopColor = mainColor;

                #region SnappShop
                color = data[_settings.GoogleSheet.ColumnIndex.SnappShopColor].ToString().Trim();
                excel.SnappShopLink = data[_settings.GoogleSheet.ColumnIndex.SnappShopLink].ToString().Trim().UrlCorrection();

                List<ProductShopViewModel> productList = new();
                if (excel.SnappShopLink != null)
                {
                    productList = _cache.Get<List<ProductShopViewModel>>(excel.SnappShopLink);
                    if (productList != null && productList.Count > 0)
                    {
                        var snappShopExpressPriceList = productList.Where(q => q.DeliveryType.Equals("اکسپرس") && q.Color.Contains(color)).ToList();
                        excel.SnappShopExpressPrice = _price.GetLowestPrice(snappShopExpressPriceList);

                        var snappShopNormalPriceList = productList.Where(q => q.DeliveryType.Equals("عادی") && q.Color.Contains(color)).ToList();
                        excel.SnappShopNormalPrice = _price.GetLowestPrice(snappShopNormalPriceList);

                        var snappShopExNlPriceList = productList.Where(q => q.DeliveryType.Equals("اکسپرس - عادی") && q.Color.Contains(color)).ToList();
                        excel.SnappShopExNlPrice = _price.GetLowestPrice(snappShopExNlPriceList);
                    }
                }
                #endregion

                #region Best Purchase
                if (excel.SnappShopLink != null)
                {
                    //List<ProductShopViewModel> productList = _cache.Get<List<ProductShopViewModel>>(excel.SnappShopLink);
                    List<ProductShopViewModel> snappShopExpressPriceList = new();
                    List<ProductShopViewModel> mobile140PriceList = new();
                    List<ProductShopViewModel> gooshiShopPriceList = new();
                    List<ProductShopViewModel> lipakPriceList = new();

                    if (productList != null && productList.Count > 0)
                    {
                        snappShopExpressPriceList = productList.Where(q => q.Color.Contains(color)).ToList();
                    }

                    color = data[_settings.GoogleSheet.ColumnIndex.Mobile140Color].ToString().Trim();
                    excel.Mobile140Link = data[_settings.GoogleSheet.ColumnIndex.Mobile140Link].ToString().Trim().UrlCorrection();
                    if (color.IsNullOrEmpty() || color == "-" || color == "_")
                    {
                        color = mainColor;
                    }
                    if (!color.IsNullOrEmpty() && color != "-" && color != "_" && excel.Mobile140Link != null)
                    {
                        productList = _cache.Get<List<ProductShopViewModel>>(excel.Mobile140Link);
                        if (productList != null && productList.Count > 0)
                        {
                            mobile140PriceList = productList.Where(q => q.Color.Contains(color)).ToList();
                        }
                    }

                    color = data[_settings.GoogleSheet.ColumnIndex.GooshiShopColor].ToString().Trim();
                    excel.GooshiShopLink = data[_settings.GoogleSheet.ColumnIndex.GooshiShopLink].ToString().Trim().UrlCorrection();
                    if (color.IsNullOrEmpty() || color == "-" || color == "_")
                    {
                        color = mainColor;
                    }
                    if (!color.IsNullOrEmpty() && color != "-" && color != "_" && excel.GooshiShopLink != null)
                    {
                        productList = _cache.Get<List<ProductShopViewModel>>(excel.GooshiShopLink);
                        if (productList != null && productList.Count > 0)
                        {
                            gooshiShopPriceList = productList.Where(q => q.Color.Contains(color)).ToList();
                        }
                    }

                    color = data[_settings.GoogleSheet.ColumnIndex.LipakColor].ToString().Trim();
                    excel.LipakLink = data[_settings.GoogleSheet.ColumnIndex.LipakLink].ToString().Trim().UrlCorrection();
                    if (color.IsNullOrEmpty() || color == "-" || color == "_")
                    {
                        color = mainColor;
                    }
                    if (!color.IsNullOrEmpty() && color != "-" && color != "_" && excel.LipakLink != null)
                    {
                        productList = _cache.Get<List<ProductShopViewModel>>(excel.LipakLink);
                        if (productList != null && productList.Count > 0)
                        {
                            lipakPriceList = productList.Where(q => q.Color.Contains(color)).ToList();
                        }
                    }

                    List<ProductShopViewModel> combinedList = snappShopExpressPriceList
                                                                .Concat(mobile140PriceList)
                                                                .Concat(gooshiShopPriceList)
                                                                .Concat(lipakPriceList)
                                                                .ToList();

                    ProductShopViewModel? product = _price.GetLowestPriceWithLink(combinedList);
                    if (product != null)
                    {
                        excel.BestPurchaseLink = product.Link;
                        excel.BestPurchasePrice = product.PriceWithDiscount > 0 ? product.PriceWithDiscount : product.Price;
                    }
                }
                #endregion

                #region Viravin

                var deliveryCost = _settings.Calculator.SnappShop.DeliveryCost;
                var commission = (_settings.Calculator.SnappShop.Commission / 100);
                long priceBalanceUnit = _settings.Calculator.SnappShop.PriceBalanceUnit ?? 0;
                decimal profit = _settings.Calculator.MinimumProfitPercentage / 100;
                decimal viravinPrice = ((excel.BestPurchasePrice + (long)(profit * excel.BestPurchasePrice) + deliveryCost)) / (1 - commission);
                //viravinPrice = viravinPrice - priceBalanceUnit;

                if (excel.SnappShopExpressPrice > 0)
                {
                    var viravinExpressMinPrice = RoundPrice(viravinPrice, _settings.Calculator.RoundPriceRatio);
                    excel.ViravinExpressMinPrice = viravinExpressMinPrice;
                    var snappShopExpressPriceMin = excel.SnappShopExpressPrice - priceBalanceUnit;
                    if (snappShopExpressPriceMin > viravinExpressMinPrice)
                    {
                        excel.ViravinExpressPrice = snappShopExpressPriceMin;

                        #region Benefit
                        var top = excel.ViravinExpressPrice - (commission * excel.ViravinExpressPrice) - deliveryCost - excel.BestPurchasePrice;
                        excel.ViravinExpressBenefit = Math.Round(((top / excel.BestPurchasePrice) * 100), 2);
                        #endregion
                    }
                }

                if (excel.SnappShopNormalPrice > 0)
                {
                    var viravinNormalMinPrice = RoundPrice(viravinPrice, _settings.Calculator.RoundPriceRatio);
                    excel.ViravinNormalMinPrice = viravinNormalMinPrice;
                    var snappShopNormalPriceMin = excel.SnappShopNormalPrice - priceBalanceUnit;
                    if (snappShopNormalPriceMin > viravinNormalMinPrice)
                    {
                        excel.ViravinNormalPrice = snappShopNormalPriceMin;

                        #region Benefit
                        var top = excel.ViravinNormalPrice - (commission * excel.ViravinExpressPrice) - deliveryCost - excel.BestPurchasePrice;
                        excel.ViravinNormalBenefit = Math.Round(((top / excel.BestPurchasePrice) * 100), 2);
                        #endregion
                    }
                }

                if (excel.SnappShopExNlPrice > 0)
                {
                    var viravinExNlMinPrice = RoundPrice(viravinPrice, _settings.Calculator.RoundPriceRatio);
                    excel.ViravinExNlMinPrice = viravinExNlMinPrice;
                    var snappShopExNlPriceMin = excel.SnappShopExNlPrice - priceBalanceUnit;
                    if (snappShopExNlPriceMin > viravinExNlMinPrice)
                    {
                        excel.ViravinExNlPrice = snappShopExNlPriceMin;

                        #region Benefit
                        var top = excel.ViravinExNlPrice - (commission * excel.ViravinExpressPrice) - deliveryCost - excel.BestPurchasePrice;
                        excel.ViravinExNlBenefit = Math.Round(((top / excel.BestPurchasePrice) * 100), 2);
                        #endregion
                    }
                }
                #endregion

                excelList.Add(excel);
            }

            if (excelList != null && excelList.Count > 0)
            {
                // Save to Google Sheet
                string sheetTitle = $"QaWithCalculate_{DateTime.Now.ToFa("yyyy-MM-dd").ToString()}_{DateTime.Now.ToString("HH-mm-ss")}";
                var body = QaMapper.MapToRangeDataWithCalculate(items: excelList, withHeader: true);
                string sheetSpreadId = _settings.Calculator.SnappShop.SpreadId;
                result = await SendDataToGoogleSheetAsync(sheetSpreadId, sheetTitle, body);
            }
        }
        catch (Exception ex)
        {
            var msg = ex.Message;
            if (ex.InnerException != null && !string.IsNullOrEmpty(ex.InnerException.Message))
            {
                msg += $", Inner: {ex.InnerException.Message}";
            }
            _logger.Error($"{GetThis()}: {msg}");
            result = false;
        }

        DateTime EndDate = DateTime.Now;
        var taskDuration = EndDate - StartDate;
        _logger.Warning($"  (Duration: {taskDuration})");

        return result;
    }

    private async Task<bool> RunBoxCalculatorAsync(List<List<object>> filteredValues)
    {
        DateTime StartDate = DateTime.Now;

        bool result = false;
        List<string> downloadPath = new();

        try
        {
            List<SnappShopExcelModel> excelList = new List<SnappShopExcelModel>();
            foreach (var data in filteredValues)
            {
                try
                {
                    //if (data[_settings.GoogleSheet.ColumnIndex.SnappShopId].ToString() == "X9OW9K") {}
                    Dictionary<Domains.Enums.Shop, PriceModel?>? priceList = await _price.GetPriceListFromCacheAsync(data);
                    if (priceList != null)
                    {
                        //Dictionary<Shop, string> productLinks = new Dictionary<Shop, string>();
                        //foreach (KeyValuePair<Shop, PriceModel?> entry in priceList)
                        //{
                        //    productLinks.Add(entry.Key, (entry.Value != null) ? entry.Value.ProductLink : "");
                        //}

                        // Send To Calucator
                        EnginePriceModel? enginePric = new Engine().CalculateSnappShopPrice(priceList, _settings);
                        if (enginePric != null)
                        {
                            var link = data[_settings.GoogleSheet.ColumnIndex.SnappShopLink].ToString().Trim().UrlCorrection();
                            //if (link == "https://snappshop.ir/product/snp-2126931141")
                            //{
                            //}
                            if (!link.IsNullOrEmpty())
                            {
                                List<ProductShopViewModel> productListForBox = _cache.Get<List<ProductShopViewModel>>(link);
                                var color = data[_settings.GoogleSheet.ColumnIndex.SnappShopColor]?
               .ToString()?
               .Trim() ?? string.Empty;

                                var productBox = productListForBox?.FirstOrDefault(q => q.IsInBox && q.Color.Equals(color) && q.Seller.Trim() != _settings.ViravinNameInSnappShop);
                                if (productBox != null)
                                {
                                    var productBoxPrice = productBox.PriceWithDiscount > 0 ? productBox.PriceWithDiscount : productBox.Price;
                                    //var priceGetBox1 = productBoxPrice - (_settings.Calculator.SnappShop.PriceBalanceUnit ?? 0);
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

                                    var priceAfterDiscount = RoundPrice(priceGetBox, _settings.Calculator.RoundPriceRatio);
                                    if (enginePric.SellingPrice > 0 && priceAfterDiscount > enginePric.SellingPrice)
                                    {
                                        string productName = "";
                                        if (priceList.Keys.Contains(Domains.Enums.Shop.SnappShop))
                                        {
                                            var product = priceList[Domains.Enums.Shop.SnappShop];
                                            if (product != null && product.ProductName != null && !string.IsNullOrEmpty(product.ProductName.Trim()))
                                            {
                                                productName = $"{product.ProductName} {product.ProductColor} {product.ProductWarranty}";
                                            }
                                            else
                                            {
                                                productName = data[_settings.GoogleSheet.ColumnIndex.SnappShopProductName].ToString().Replace("\r", "").Replace("\n", "").Trim();
                                            }
                                        }
                                        else
                                        {
                                            productName = data[_settings.GoogleSheet.ColumnIndex.SnappShopProductName].ToString().Replace("\r", "").Replace("\n", "").Trim();
                                        }


                                        var discountPercentage = 1 + (_settings.Calculator.DiscountPercentage / 100);
                                        var price = RoundPrice((priceAfterDiscount * discountPercentage), _settings.Calculator.RoundPriceRatio);

                                        string? checksum = (data[_settings.GoogleSheet.ColumnIndex.SnappShopChecksum] != null) ?
                                                            data[_settings.GoogleSheet.ColumnIndex.SnappShopChecksum].ToString() :
                                                            "";
                                        string? id = (data[_settings.GoogleSheet.ColumnIndex.SnappShopId] != null) ?
                                                    data[_settings.GoogleSheet.ColumnIndex.SnappShopId].ToString() :
                                                    "";

                                        int productCode = 0;
                                        var productCodeRaw = data[_settings.GoogleSheet.ColumnIndex.SnappShopProductCode]?
                                                                .ToString()?
                                                                .Replace(",", "")
                                                                .Trim();

                                        if (!string.IsNullOrEmpty(productCodeRaw))
                                        {
                                            int.TryParse(productCodeRaw, out productCode);
                                        }


                                        SnappShopExcelModel excel = new SnappShopExcelModel
                                        {
                                            Id = id ?? "",
                                            Category = productBox.Category,
                                            ProductTitle = productName,
                                            SellerCode = "",
                                            ProductCode = productCode,
                                            Active = 1,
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
                                            DiscountEndDate = $"{DateTime.Now.ToFa("yyyy")}/{DateTime.Now.ToFa("MM")}/{_settings.LastMonthDay.ToString()}",
                                            DiscountEndTime = "23:59",
                                            Checksum = checksum ?? ""
                                        };

                                        excelList.Add(excel);
                                    }
                                }
                            }
                        }
                    }
                }
                catch (Exception ex)
                {
                    string? id = (data[_settings.GoogleSheet.ColumnIndex.SnappShopId] != null) ?
                                 data[_settings.GoogleSheet.ColumnIndex.SnappShopId].ToString() :
                                 "";
                    var msg = ex.Message;
                    if (ex.InnerException != null && !string.IsNullOrEmpty(ex.InnerException.Message))
                    {
                        msg += $", Inner: {ex.InnerException.Message}";
                    }
                    _logger.Error($"{GetThis()}: ID={id} - {msg}");

                    Console.WriteLine(msg);

                    SnappShopExcelModel excel = new SnappShopExcelModel
                    {
                        Id = id ?? "",
                        Category = "Error!!!",
                        ProductTitle = "Error!!!",
                        SellerCode = "Error!!!"
                    };
                    excelList.Add(excel);
                }

            }

            if (excelList != null && excelList.Count > 0)
            {
                var calculator = _settings.Calculator;
                IList<IList<object>> body = SnappShopPriceExcelMapper.MapToRangeData(items: excelList, withHeader: true);
                string title = $"Profit_{_settings.Calculator.MinimumProfitPercentage}%_Commission_{_settings.Calculator.SnappShop.Commission}%_{DateTime.Now.ToFa("yyyy-MM-dd").ToString()}_{DateTime.Now.ToString("HH-mm-ss")}";

                switch (calculator.Convertor)
                {
                    case Convertor.GoogleSheet:
                        result = await SendDataToGoogleSheetAsync(calculator.SnappShop.SpreadId, title, body);
                        if (result)
                        {
                            downloadPath.Add($"Google Sheet:  (Viravin - SnappShop Price List) and Sheet name:  ({title})");
                        }
                        break;
                    case Convertor.Excel:
                        result = await _excel.GenerateExcelWithFormatAsync(excelList, title, calculator.ExcelFilePath);
                        if (result)
                        {
                            downloadPath.Add("Excel File:  " + Path.Combine(calculator.ExcelFilePath, title + ".xlsx"));
                        }
                        break;
                    case Convertor.GoogleSheet_Excel:
                        List<Task<bool>> tasks =
                        [
                            Task.Run(() => SendDataToGoogleSheetAsync(calculator.SnappShop.SpreadId, title, body)),
                                Task.Run(() => _excel.GenerateExcelWithFormatAsync(excelList, title, calculator.ExcelFilePath)),
                            ];
                        bool[] results = await Task.WhenAll(tasks);
                        result = results.All(r => r);
                        if (result)
                        {
                            downloadPath.Add($"Google Sheet:  (Viravin - SnappShop Price List) and Sheet Title:  ({title})");
                            downloadPath.Add("Excel File:  " + Path.Combine(calculator.ExcelFilePath, title + ".xlsx"));
                        }
                        break;
                }
            }
        }
        catch (Exception ex)
        {
            var msg = ex.Message;
            if (ex.InnerException != null && !string.IsNullOrEmpty(ex.InnerException.Message))
            {
                msg += $", Inner: {ex.InnerException.Message}";
            }
            _logger.Error($"{GetThis()}: {msg}");

            result = false;
        }

        DateTime EndDate = DateTime.Now;
        var taskDuration = EndDate - StartDate;
        _logger.Warning($"  (Duration: {taskDuration})");

        return result;
    }

    private async Task<bool> RunAllSiteAsync(List<List<object>> filteredValues)
    {
        DateTime StartDate = DateTime.Now;
        bool result = false;
        IList<IList<object>> excelList = new List<IList<object>>();

        try
        {
            foreach (var data in filteredValues)
            {
                Dictionary<Domains.Enums.Shop, PriceModel?>? priceList = await _price.GetPriceListFromCacheAsync(data);
                if (priceList != null)
                {
                    //_settings.Calculator.SnappShop.Commission = 0;
                    EnginePriceModel? enginePric = new Engine().CalculateSnappShopPrice(priceList, _settings);
                    if (enginePric != null)
                    {
                        var link = data[_settings.GoogleSheet.ColumnIndex.SnappShopLink].ToString().Trim().UrlCorrection();
                        if (!link.IsNullOrEmpty())
                        {
                            List<ProductShopViewModel> productListForBox = _cache.Get<List<ProductShopViewModel>>(link);
                            var color = data[_settings.GoogleSheet.ColumnIndex.SnappShopColor].ToString().Trim();
                            var productBox = productListForBox?.FirstOrDefault(q => q.IsInBox && q.Color.Equals(color) && q.Seller.Trim() != _settings.ViravinNameInSnappShop);
                            if (productBox != null)
                            {
                                var productBoxPrice = productBox.PriceWithDiscount > 0 ? productBox.PriceWithDiscount : productBox.Price;
                                //var priceGetBox1 = productBoxPrice - (_settings.Calculator.SnappShop.PriceBalanceUnit ?? 0);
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

                                var priceAfterDiscount = RoundPrice(priceGetBox, _settings.Calculator.RoundPriceRatio);
                                if (enginePric.SellingPrice > 0 && priceAfterDiscount > enginePric.SellingPrice)
                                {
                                    if (result == false)
                                    {
                                        IList<object> lst = new List<object>();
                                        lst.Add("Name");
                                        lst.Add("Link");
                                        lst.Add("Our Price");
                                        lst.Add("Snapp Box Price");
                                        foreach (KeyValuePair<Domains.Enums.Shop, PriceModel?> entry in priceList)
                                        {
                                            if (entry.Key != Domains.Enums.Shop.SnappShop)
                                            {
                                                lst.Add($"{entry.Key.ToString()} Link");
                                                lst.Add($"{entry.Key.ToString()} Price");
                                            }
                                        }
                                        excelList.Add(lst);
                                        result = true;
                                    }

                                    string productName = "";
                                    if (priceList.Keys.Contains(Domains.Enums.Shop.SnappShop))
                                    {
                                        var product = priceList[Domains.Enums.Shop.SnappShop];
                                        if (product != null && product.ProductName != null && !string.IsNullOrEmpty(product.ProductName.Trim()))
                                        {
                                            productName = $"{product.ProductName} {product.ProductColor} {product.ProductWarranty}";
                                        }
                                        else
                                        {
                                            productName = data[_settings.GoogleSheet.ColumnIndex.SnappShopProductName].ToString().Replace("\r", "").Replace("\n", "").Trim();
                                        }
                                    }
                                    else
                                    {
                                        productName = data[_settings.GoogleSheet.ColumnIndex.SnappShopProductName].ToString().Replace("\r", "").Replace("\n", "").Trim();
                                    }

                                    var discountPercentage = 1 + (_settings.Calculator.DiscountPercentage / 100);
                                    var price = RoundPrice((priceAfterDiscount * discountPercentage), _settings.Calculator.RoundPriceRatio);

                                    var snappShopPrice = priceList[Domains.Enums.Shop.SnappShop].ProductPrice;

                                    IList<object> list = new List<object>();
                                    list.Add(productName);
                                    list.Add(link);
                                    list.Add(priceAfterDiscount);
                                    list.Add(snappShopPrice);
                                    foreach (KeyValuePair<Domains.Enums.Shop, PriceModel?> entry in priceList)
                                    {
                                        if (entry.Key != Domains.Enums.Shop.SnappShop)
                                        {
                                            if (entry.Value != null)
                                            {
                                                list.Add(entry.Value.ProductLink);
                                                list.Add(entry.Value.ProductPrice);
                                            }
                                            else
                                            {
                                                list.Add("");
                                                list.Add("");
                                            }
                                        }
                                    }
                                    excelList.Add(list);
                                }
                            }
                        }
                    }
                }
            }

            string title = "";
            if (excelList.Count > 0)
            {
                var calculator = _settings.Calculator;
                title = $"All_Profit_{_settings.Calculator.MinimumProfitPercentage}%_Commission_{_settings.Calculator.SnappShop.Commission}%_{DateTime.Now.ToFa("yyyy-MM-dd").ToString()}_{DateTime.Now.ToString("HH-mm-ss")}";
                await SendDataToGoogleSheetAsync(calculator.SnappShop.SpreadId, title, excelList);
            }

            DateTime EndDate = DateTime.Now;
            var taskDuration = EndDate - StartDate;
            _logger.Warning($"Calculate and save data to GoogleSheet (Duration: {taskDuration})");
        }
        catch (Exception ex)
        {
            var msg = ex.Message;
            if (ex.InnerException != null && !string.IsNullOrEmpty(ex.InnerException.Message))
            {
                msg += $", Inner: {ex.InnerException.Message}";
            }
            _logger.Error($"{GetThis()}: {msg}");

            result = false;
        }

        return result;
    }

    private async Task<bool> RunSnappShopAdminAsync(List<List<object>> filteredValues, List<ProductList_Data> productListData, List<SnappShopProduct> snappShopProducts)
    {
        DateTime StartDate = DateTime.Now;
        bool result = false;
        var dbContext = _dbService.DbContext();
        Console.WriteLine();
        Console.WriteLine($"Start of Run SnappShop Admin at {StartDate.ToFa("yyyy-MM-dd").ToString()} {StartDate.ToString("HH:mm:ss")}");
        Console.WriteLine();

        try
        {
            int snappShopLinkIndex = _settings.GoogleSheet.ColumnIndex.SnappShopLink;
            int snappShopColorIndex = _settings.GoogleSheet.ColumnIndex.SnappShopColor;
            filteredValues = filteredValues.DistinctBy(row => new { Key1 = row[snappShopLinkIndex], Key2 = row[snappShopColorIndex] }).ToList();

            if (_settings.Calculator.SnappShop.UseTokenApi)
            {
                if (!await ChangeAllProductStockAsync())
                {
                    Console.WriteLine("Error in Disable All Product!");
                    _logger.Error($"{GetThis()}: Error in Disable All Product!");
                    return false;
                }
            }
            else
            {
                if (!await DisableAllProductAsync())
                {
                    Console.WriteLine("Error in Disable All Product!");
                    _logger.Error($"{GetThis()}: Error in Disable All Product!");
                    return false;
                }
            }

            StartDate = DateTime.Now;

            var crawler = dbContext.Crawlers.FirstOrDefault(q => q.IsActive);
            if (crawler == null)
            {
                Console.WriteLine("Error in finding the crawler!");
                _logger.Error($"{GetThis()}: Error in finding the crawler!");
                return false;
            }

            Domains.PriceUpdate priceUpdate = new Domains.PriceUpdate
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

            foreach (var data in filteredValues)
            {
                try
                {
                    Dictionary<Domains.Enums.Shop, PriceModel?>? priceList = await _price.GetPriceListFromDBAsync(data);
                    //if (priceList != null && data[12] != null && data[12].ToString() == "https://snappshop.ir/product/snp-1835247791")
                    if (priceList != null)
                    {
                        ExtraPriceModel? extraPrice = null;
                        var chargerPrice = data[_settings.GoogleSheet.ColumnIndex.ChargerPrice];
                        if (chargerPrice != null && chargerPrice.ToString()!.Trim() != "")
                        {
                            long cPrice = 0;
                            long.TryParse(chargerPrice.ToString()!.Replace(",", "").Trim(), out cPrice);
                            if (cPrice > 0)
                            {
                                extraPrice = new ExtraPriceModel { ChargerPrice = cPrice };
                            }
                        }
                        EnginePriceModel? enginePric = new Engine().CalculateSnappShopPrice(priceList, _settings, extraPrice);
                        if (enginePric != null)
                        {
                            var link = data[_settings.GoogleSheet.ColumnIndex.SnappShopLink].ToString()!.Trim().UrlCorrection();
                            if (!link.IsNullOrEmpty())
                            {
                                List<Domains.Product> productListForBox = dbContext.Products.Where(q => q.Link == link && q.CrawlerId == crawler.Id).ToList();
                                //List<ProductShopViewModel> productListForBox = _cache.Get<List<ProductShopViewModel>>(link);
                                var color = data[_settings.GoogleSheet.ColumnIndex.SnappShopColor].ToString()!.Trim();
                                var productBox = productListForBox?.FirstOrDefault(q => q.IsInBox && q.Color.Equals(color) && q.Seller.Trim() != _settings.ViravinNameInSnappShop);
                                if (productBox != null)
                                {
                                    var productBoxPrice = productBox.PriceWithDiscount > 0 ? productBox.PriceWithDiscount : productBox.Price;
                                    //var priceGetBox1 = productBoxPrice - (_settings.Calculator.SnappShop.PriceBalanceUnit ?? 0);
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

                                    if (mainPrice > 0)
                                    {
                                        dynamic? snappProduct = null;

                                        if (_settings.Calculator.SnappShop.UseTokenApi)
                                        {
                                            var snpPrd = snappShopProducts.FirstOrDefault(q => q.Link.Contains(link.Replace("?nip", "")) && q.Color == color);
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
                                            var snpPrd = productListData.FirstOrDefault(q => q.Url.Contains(link.Replace("https://snappshop.ir", "").Replace("?nip", "")) && q.VariationAttributes.First().Value.Title == color);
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

                                        if (snappProduct != null)
                                        {
                                            // save 2 DB
                                            Domains.ProductPriceUpdate productPriceUpdate = new Domains.ProductPriceUpdate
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

                                            int capacity = _settings.Calculator.SnappShop.MaximumOrder; //سقف سفارش
                                            int stock = _settings.Calculator.SnappShop.Stock;  //موجودی فروشگاه
                                            long price = 0;
                                            long? specialPrice = null;
                                            ProductUpdate_HasDiscount hasDiscount = new();
                                            string? specialPriceStartAt = null;
                                            string? specialPriceEndAt = null;
                                            int? specialPriceStock = null;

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

                                            // update product on admin

                                            var currentProduct = await dbContext.Products.FirstOrDefaultAsync(p => p.Id == enginePric.ProductId);
                                            long currentPrice = 0;
                                            if (currentProduct != null)
                                            {
                                                currentPrice = currentProduct.PriceWithDiscount > 0 ? currentProduct.PriceWithDiscount : currentProduct.Price;
                                            }

                                            if (_settings.Calculator.SnappShop.UseTokenApi)
                                            {
                                                ProductAutomationLUpdate_Product prdUpdateModel = new()
                                                {
                                                    Price = price,
                                                    Stock = stock,
                                                    Capacity = capacity,
                                                    //HasDiscount = hasDiscount,
                                                    //SpecialPrice = specialPrice != null ? specialPrice : 0,
                                                    //SpecialPriceStartAt = specialPriceStartAt != null ? specialPriceStartAt : "",
                                                    //SpecialPriceEndAt = specialPriceEndAt != null ? specialPriceEndAt : "",
                                                    //SpecialPriceStock = specialPriceStock != null ? specialPriceStock : 0,
                                                    Id = snappProduct.Id,
                                                    //Sku = $"{productPriceUpdate.Id.ToString()}|{productPriceUpdate.Shop.ToString()}" + (currentPrice > 0 ? $"|{currentPrice}" : "")
                                                    Sku = $"{productPriceUpdate.Id.ToString()}"
                                                };
                                                ProductsUpdateList.Add(prdUpdateModel);

                                                //token = _settings.Calculator.SnappShop.TokenApi;
                                                //SnappShopAdmin.Services.Automation.ProductService pService = new();
                                                //ProductAutomationLUpdateModel productLst = new();
                                                //productLst.Products.Add(prdUpdateModel);
                                                //Result<List<ProductAutomationLUpdateResponseModel>> resultUpdate = await pService.ProductUpdateAsync(token, shopCode, productLst);

                                                //if (resultUpdate != null && resultUpdate.IsSuccess)
                                                //{
                                                //    await dbContext.SaveChangesAsync();
                                                //    Console.WriteLine("Insert: " + productPriceUpdate.Id.ToString());
                                                //    indxUpdate++;
                                                //}
                                                //else if (resultUpdate != null && resultUpdate.IsFailed)
                                                //{
                                                //    var msg = "";
                                                //    int index = 1;
                                                //    foreach (var item in resultUpdate.Errors)
                                                //    {
                                                //        msg += $"{index}-{item} , ";
                                                //        index++;
                                                //    }
                                                //    _logger.Error($"{GetThis()}: {msg}");
                                                //    Console.WriteLine("Error: " + msg);
                                                //}
                                            }
                                            else
                                            {
                                                token = _settings.Calculator.SnappShop.Token;
                                                SnappShopAdmin.Services.ProductService productService = new();

                                                ProductUpdateModel productUpdateModel = new ProductUpdateModel
                                                {
                                                    Price = price,
                                                    Stock = stock,
                                                    //Sku = snappProduct.Sku ?? "",
                                                    //Sku = $"{productPriceUpdate.Id.ToString()}|{productPriceUpdate.Shop.ToString()}" + (currentPrice > 0 ? $"|{currentPrice}" : ""),
                                                    Sku = $"{productPriceUpdate.Id.ToString()}",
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

                                                Result<bool> resultUpdate = await productService.ProductUpdateAsync(token, shopCode, snappProduct.Id, productUpdateModel);
                                                if (resultUpdate != null && resultUpdate.IsSuccess)
                                                {
                                                    await dbContext.SaveChangesAsync();
                                                    Console.WriteLine("Insert: " + productPriceUpdate.Id.ToString());
                                                    indxUpdate++;
                                                }
                                                else if (resultUpdate != null && resultUpdate.IsFailed)
                                                {
                                                    var msg = "";
                                                    int index = 1;
                                                    foreach (var item in resultUpdate.Errors)
                                                    {
                                                        msg += $"{index}-{item} , ";
                                                        index++;
                                                    }
                                                    _logger.Error($"{GetThis()}: {msg}");
                                                    Console.WriteLine("Error: " + msg);
                                                }
                                            }
                                        }
                                    }
                                }
                            }
                        }
                    }
                }
                catch (Exception ex)
                {
                    var msg = ex.Message;
                    if (ex.InnerException != null && !string.IsNullOrEmpty(ex.InnerException.Message))
                    {
                        msg += $", Inner: {ex.InnerException.Message}";
                    }
                    _logger.Error($"{GetThis()}: {msg}");
                    Console.WriteLine("Error: " + msg);
                }

                Console.WriteLine("Finish Task: " + indx);
                indx++;
            }

            if (ProductsUpdateList.Count > 0)
            {
                await dbContext.SaveChangesAsync();

                ProductsUpdateList = ProductsUpdateList.DistinctBy(p => p.Id).ToList();

                token = _settings.Calculator.SnappShop.TokenApi;
                SnappShopAdmin.Services.Automation.ProductService pService = new();

                List<string> errList = new();
                int batchSize = 50;

                ProductAutomationLUpdateModel productLst = new();
                for (int index = 0; index < ProductsUpdateList.Count; index += batchSize)
                {
                    var puList = ProductsUpdateList.Skip(index).Take(batchSize).ToList();
                    productLst.Products = puList;
                    //productLst.Products = ProductsUpdateList;
                    var resultUpdate = await pService.ProductUpdateAsync(token, shopCode, productLst, _settings.Calculator.SnappShop.UserAgent);
                    if (resultUpdate != null && resultUpdate.IsSuccess)
                    {
                        indxUpdate++;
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
                        //_logger.Error($"{msg}");
                        errList.Add(msg);
                    }
                    else if (resultUpdate == null)
                    {
                        errList.Add("Error in Product Update Service!");
                    }
                }
                if (errList.Count > 0)
                {
                    _logger.Error($"{GetThis()}: {GetAllResultErrorMessages(errList)}");
                    result = false;
                }
                else
                {
                    result = true;
                }
            }

            DateTime EndDate = DateTime.Now;
            var taskDuration = EndDate - StartDate;
            _logger.Warning($"Calculate and Update SnappShop Admin (Duration: {taskDuration})");

            Console.WriteLine();
            Console.WriteLine($"End of Run SnappShop Admin at {EndDate.ToFa("yyyy-MM-dd").ToString()} {EndDate.ToString("HH:mm:ss")} (Duration: {taskDuration})");
            Console.WriteLine();
            Console.WriteLine("Product Updated: " + indxUpdate);
        }
        catch (Exception ex)
        {
            var msg = ex.Message;
            if (ex.InnerException != null && !string.IsNullOrEmpty(ex.InnerException.Message))
            {
                msg += $", Inner: {ex.InnerException.Message}";
            }
            _logger.Error($"{GetThis()}: {msg}");

            result = false;
        }
        finally
        {
            dbContext.Dispose();
        }

        return result;
    }

    private async Task<bool> DisableAllProductAsync()
    {
        DateTime StartDate = DateTime.Now;
        bool result = false;
        var token = _settings.Calculator.SnappShop.Token;
        var shopCode = _settings.Calculator.SnappShop.ShopCode;

        List<ProductList_Data> productListData = new List<ProductList_Data>();
        List<string> productLinkList = new List<string>();
        try
        {
            InformationService informationService = new InformationService();
            //var categories = await informationService.GetCategoriesAsync(token, shopCode);
            //if (categories.IsSuccess)
            //{
            //string catIdMobile = categories.Value.Data.FirstOrDefault(q => q.Title.Equals("موبایل"))?.Id!;
            //string catIdWearableGadget = categories.Value.Data.FirstOrDefault(q => q.Title.Equals("ساعت هوشمند"))?.Id!;
            //string catIdHeadset = categories.Value.Data.FirstOrDefault(q => q.Title.Equals("هدفون، ایرفون، هدست و میکروفون"))?.Id!;
            //string catIdTablet = categories.Value.Data.FirstOrDefault(q => q.Title.Equals("تبلت"))?.Id!;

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
                var pList = await productService.ProductListAsync(token, shopCode, 1, categoryId: categoryId);
                if (pList.IsSuccess && pList.Value.Data != null)
                {
                    productListData = productListData.Concat(pList.Value.Data!).ToList();
                    if (pList.Value.Meta.Pagination.TotalPages > 1)
                    {
                        for (int i = 2; i <= pList.Value.Meta.Pagination.TotalPages; i++)
                        {
                            pList = await productService.ProductListAsync(token, shopCode, i, categoryId: categoryId);
                            if (pList.IsSuccess)
                            {
                                productListData = productListData.Concat(pList.Value.Data!).ToList();
                            }
                            else
                            {
                                _logger.Error($"{GetThis()}: {GetAllResultErrorMessages(pList.Errors)}");
                            }
                        }
                    }
                }
                else
                {
                    string msg = "ProductList not found!!!";
                    foreach (var err in pList.Errors)
                    {
                        msg += ", " + err;
                    }
                    Console.WriteLine($"{msg}");
                    _logger.Error($"{GetThis()}: {msg}");
                }
            }

            productLinkList = productListData
                .Where(p => p.Active)
                .Select(p => p.Id)
                .Distinct()
                .ToList();

            foreach (var productId in productLinkList)
            {
                var rtn = await productService.ProductChangeStatusAsync(token, Status.InActive, shopCode, productId);
                if (rtn.IsFailed)
                {
                    _logger.Error($"{GetThis()}: {GetAllResultErrorMessages(rtn.Errors)}");
                }
            }

            Console.WriteLine(productLinkList.Count + " Disabled");
            Console.WriteLine();
            //}
            result = true;
        }
        catch (Exception ex)
        {
            var msg = ex.Message;
            if (ex.InnerException != null && !string.IsNullOrEmpty(ex.InnerException.Message))
            {
                msg += $", Inner: {ex.InnerException.Message}";
            }
            _logger.Error($"{GetThis()}: {msg}");

            result = false;
        }

        DateTime EndDate = DateTime.Now;
        var taskDuration = EndDate - StartDate;
        _logger.Warning($"Disabled All Products (Duration: {taskDuration})");

        return result;
    }

    private async Task<bool> ChangeAllProductStockAsync(int stock = 0)
    {
        DateTime StartDate = DateTime.Now;
        Console.WriteLine("Start Change All Product Stock");
        bool result = false;
        var token = _settings.Calculator.SnappShop.TokenApi;
        var shopCode = _settings.Calculator.SnappShop.ShopCode;
        var dbContext = _dbService.DbContext();
        try
        {
            var products = dbContext.SnappShopProducts.ToList();

            List<ProductAutomationChangeUpdate_Product> productUpdateList = new();
            ProductAutomationChangeUpdateModel updateList = new();
            foreach (var product in products)
            {
                ProductAutomationChangeUpdate_Product updProduct = new()
                {
                    Id = product.UniqId,
                    Stock = stock,
                    Price = 1001
                };
                productUpdateList.Add(updProduct);
            }

            Console.WriteLine($"All Product: {productUpdateList.Count}");

            //updateList.Products = productUpdateList;

            SnappShopAdmin.Services.Automation.ProductService productService = new();

            //Amin
            //_logger.Warning("=============================================================================================");
            //_logger.Warning("updateList:");
            //_logger.Warning(JsonConvert.SerializeObject(updateList));
            //_logger.Warning("=============================================================================================");

            List<string> errList = new();
            int batchSize = 50;
            for (int index = 0; index < productUpdateList.Count; index += batchSize)
            {
                var puList = productUpdateList.Skip(index).Take(batchSize).ToList();
                updateList.Products = puList;
                var updateResult = await productService.ProductChangeStockAsync(token, shopCode, updateList, _settings.Calculator.SnappShop.UserAgent);
                if (updateResult != null)
                {
                    if (updateResult.IsSuccess)
                    {
                        foreach (var product in updateResult.Value)
                        {
                            foreach (var msg in product.Messages)
                            {
                                //errList.Add(msg);
                                _logger.Error($"{GetThis()}: product: id: {product.Id}, Sku: {product.Sku}, msg: {msg}");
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
                    var msg = $"{GetThis()}: Error in ProductUpdateAsync!";
                    errList.Add(msg);
                }
                Console.WriteLine($"Set Stock for Products in batch #{(index + 1)}");
            }
            if (errList.Count > 0)
            {
                _logger.Error($"{GetThis()}: {GetAllResultErrorMessages(errList)}");
                result = false;
                Console.WriteLine($"{GetThis()}: {GetAllResultErrorMessages(errList)}");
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
            {
                msg += $", Inner: {ex.InnerException.Message}";
            }
            _logger.Error($"{GetThis()}: {msg}");
            Console.WriteLine($"{GetThis()}: {msg}");

            result = false;
        }
        finally
        {
            dbContext.Dispose();
        }

        Console.WriteLine("Finish Change All Product Stock");
        DateTime EndDate = DateTime.Now;
        var taskDuration = EndDate - StartDate;
        _logger.Warning($"Changed All Products Stock (set to: {stock.ToString()}) (Duration: {taskDuration})");

        return result;
    }

    private async Task<bool> SaveSnappShopProductsToDB()
    {
        string token = _settings.Calculator.SnappShop.Token;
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

        LoginService loginService = new LoginService();
        await loginService.PreLoginAsync(phoneNumber!);

    inja2:
        Console.WriteLine();
        Console.Write("Please enter SnapShop OTP:  ");
        var otp = Console.ReadLine();
        if (otp.IsNullOrEmpty())
        {
            Console.WriteLine();
            Console.WriteLine("otp is empaty!");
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
        List<string> errorList = new List<string>();
        ApplicationDbContext? dbContext = null;
        List<ProductList_Data> productListData = new List<ProductList_Data>();
        //{ "HomeGamingConsoles", "ngywqR" }
        Dictionary<string, object> categories = new()
        {
            { "Mobile", new { Id = "AqZkDJ", FaName = "موبایل", EnName = "Mobile" } },
            { "WearableGadget", new { Id = "5Db1Lq", FaName = "ساعت هوشمند", EnName = "Wearable Gadget" } },
            //{ "Headset", new { Id = "JqlK0Z", FaName = "هدفون، ایرفون، هدست و میکروفون", EnName = "Headset" } },
            //{ "Tablet", new { Id = "rg3QqA", FaName = "تبلت", EnName = "Tablet" } },
            //{ "SmartWristband", new { Id = "3gR3W0", FaName = "مچ بند هوشمند", EnName = "Smart Wristband" } },
            //{ "HomeGamingConsoles", new { Id = "ngywqR", FaName = "کنسول خانگی", EnName = "Home Gaming Consoles" } }
        };


        Result<ProductListModel> pList;

        try
        {
            dbContext = _dbService.DbContext();
            SnappShopAdmin.Services.ProductService productService = new();

            var allSnappShopProducts = dbContext.SnappShopProducts.ToList();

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
                        if (pList.Value.Meta.Pagination.TotalPages > 1)
                        {
                            for (int i = 2; i <= pList.Value.Meta.Pagination.TotalPages; i++)
                            {
                                pList = await productService.ProductListAsync(token, shopCode, i, categoryId: categoryId);
                                if (pList.IsSuccess)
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
                    productListData = productListData.Where(p => !allSnappShopProducts.Any(sp => sp.UniqId == p.Id)).ToList();
                    if (productListData.Count() > 0)
                    {
                        Console.WriteLine($"All Products in {categoryEnName!}: {productListData.Count}");
                        int index = 1;
                        foreach (ProductList_Data product in productListData)
                        {
                            try
                            {
                                SnappShopProduct snappShopProduct = new SnappShopProduct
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
                                    Color = product.VariationAttributes.FirstOrDefault(c => c.Attribute.SwatchType == "color")?.Value.Title,
                                    IsActive = true
                                };
                                dbContext.SnappShopProducts.Add(snappShopProduct);
                                await dbContext.SaveChangesAsync();
                            }
                            catch (Exception ex)
                            {
                                string err = $"Error in {GetThis()} : {product.Id} - {GetAllErrorMessages(ex)}";
                                Console.WriteLine(err);
                                errorList.Add(err);
                            }
                            Console.WriteLine($"insert Product # {index} - {product.Id}");
                            index++;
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
            if (dbContext != null)
            {
                dbContext.Dispose();
            }
        }
        if (errorList.Count > 0)
        {
            string fileName = $"{DateTime.Now.ToString("yyyyMMdd-HHmmss")}-errors.txt";
            File.WriteAllLines(@"C:\Logs\" + fileName, errorList);
        }
        Console.WriteLine("Finish Process...");
        return true;
    }
    #endregion
}
