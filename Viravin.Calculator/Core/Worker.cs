using Calculator;
using Crawler.Core;
using Domains.Enums;
using Domains.Models.Calculator;
using Domains.ViewModels;
using GiliX.Common;
using Microsoft.Extensions.Options;
using PersianDate.Standard;
using Serilog;
using Viravin.Calculator.Base;
using Viravin.Calculator.Cache;
using Viravin.Calculator.Infrastructure;
using Viravin.Calculator.Mapper;

namespace Viravin.Calculator.Core
{
    public class Worker : BaseClass
    {
        #region Fields and Variables
        private static readonly ILogger _logger = Log.ForContext<Worker>();
        private readonly SettingsModel _settings;
        private readonly GoogleSheet _googleSheet;
        private readonly Price _price;
        private readonly CacheService _cache;
        private readonly Excel _excel;
        //private readonly CacheManager _cache;
        #endregion

        #region Constructor
        public Worker(IOptions<SettingsModel> settings, GoogleSheet googleSheet, Price price, CacheService cache, Excel excel)
        {
            _googleSheet = googleSheet;
            _settings = settings.Value;
            _price = price;
            _cache = cache;
            _excel = excel;
        }
        #endregion

        #region Main Methods
        public async Task StartAsync()
        {
            if (_settings == null)
            {
                _logger.Error($"{GetThis()}: Settings not found!");
                return;
            }

            List<List<object>>? dataList = await _googleSheet.GetGoogleSheetDataAsync(_settings.GoogleSheet.Name, _settings.GoogleSheet.ColumnRange, _settings.GoogleSheet.SpreadId);
            //filteredList = filteredList.Take(20).ToList();

            if (dataList != null && dataList.Count > 0)
            {
                var statusIndex = _settings.GoogleSheet.ColumnIndex.Status;
                var snappShopIdIndex = _settings.GoogleSheet.ColumnIndex.SnappShopId;
                var filteredValues = dataList
                                     .Skip(1)
                                     .Where(q => !string.IsNullOrEmpty(q[snappShopIdIndex].ToString().Trim()) &&
                                                 !q[snappShopIdIndex].ToString().ToLower().Contains("#n/a") &&
                                                 q[statusIndex].ToString().ToLower().Trim().Equals("ok"))
                .ToList();

                //filteredValues = filteredValues.Take(20).ToList();

                if (_settings.UseCacheFile)
                {
                    if (!_cache.LoadCacheFromFile<List<ProductShopViewModel>>())
                    {
                        await FillingCacheAsync(filteredValues);
                    }
                }
                else
                {
                    await FillingCacheAsync(filteredValues);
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
                    case CalculatorType.SnappShopFinal:
                    default:
                        await RunCalculatorAsync(filteredValues);
                        break;
                }
            }
            return;
        }

        private async Task<bool> FillingCacheAsync(List<List<object>> filteredValues)
        {
            _cache.ClearAll();

            DateTime StartDate = DateTime.Now;
            DateTime EndDate = DateTime.Now;
            var taskDuration = EndDate - StartDate;

            Console.WriteLine();
            Console.WriteLine();
            Console.WriteLine();
            Console.WriteLine($"Start of Finding All Data at {StartDate.ToFa("yyyy-MM-dd").ToString()} {StartDate.ToString("HH:mm:ss")}");
            Console.WriteLine();
            Console.WriteLine();
            Console.WriteLine();

            bool result = false;

            try
            {
                foreach (var shop in Enum.GetValues<Shop>())
                {
                    if (ShopMappings(_settings).TryGetValue(shop, out var mapping))
                    {
                        ShopCreator? shopCreator = mapping.shopCreator;
                        if (shopCreator != null && shopCreator.IsActive)
                        {
                            int columnLinkIndex = mapping.linkIndex;
                            List<object> links = filteredValues.Select(row => row[columnLinkIndex]).Distinct().ToList();
                            if (links.Count > 0)
                            {
                                await ShopFillCacheAsync(shop, shopCreator, links);
                            }
                        }
                    }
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

                Console.WriteLine(msg);

                result = false;

                EndDate = DateTime.Now;
                taskDuration = EndDate - StartDate;
            }

            EndDate = DateTime.Now;
            taskDuration = EndDate - StartDate;
            Console.WriteLine();
            Console.WriteLine();
            Console.WriteLine($"End of Finding All Data at {EndDate.ToFa("yyyy-MM-dd").ToString()} {EndDate.ToString("HH:mm:ss")} (Duration: {taskDuration})");
            Console.WriteLine();

            string cacheFile = $"cache_{EndDate.ToFa("yyyy-MM-dd").ToString()}_{EndDate.ToString("HH-mm-ss")}.json";
            _cache.SaveCacheToFile(cacheFile);

            return result;
        }

        private async Task<bool> ShopFillCacheAsync(Shop shop, ShopCreator shopCreator, List<object> links)
        {
            bool result = false;
            try
            {
                int index = 0;
                int totalTasks = links.Count;
                int batchSize = (shopCreator.Options != null) ? shopCreator.Options.BatchSizeForRunTasks : _settings.Calculator.BatchSizeForRunTasks;
                DateTime StartDate = DateTime.Now;
                var shopName = ReverseStringWithNumbers(shopCreator.Name);

                Console.Write($"Crawling ({totalTasks} links) on ");
                Console.ForegroundColor = shopCreator.Color;
                Console.Write(shopName);
                Console.ForegroundColor = ConsoleColor.White;
                Console.ResetColor();
                //Console.Write($" at  {StartDate.ToFa("yyyy-MM-dd").ToString()} {StartDate.ToString("HH:mm:ss")} (Method: {shopCreator.Options.Method.ToString()})");
                Console.Write($" (Method: {shopCreator.Options.Method.ToString()})");
                Console.WriteLine();
                Console.WriteLine();

                var progress = new ProgressBar();


                var lastValues = links.Where(q => q != null && !string.IsNullOrEmpty(q.ToString().Replace("-", "").Replace("_", "").Trim())).ToList();
                for (int i = 0; i < lastValues.Count; i += batchSize)
                {
                    var tasks = new List<Task>();
                    var linkBatchList = lastValues.Skip(i).Take(batchSize).ToList();
                    foreach (var link in linkBatchList)
                    {
                        var url = link.ToString().Trim().UrlCorrection();
                        tasks.Add(Task.Run(() => _price.GetAllShopDataAsync(shopCreator, url)));
                    }
                    await Task.WhenAll(tasks);
                    progress.Report((double)((index * 100) / totalTasks) / 100);
                    index += linkBatchList.Count();
                }
                DateTime EndDate = DateTime.Now;
                var taskDuration = EndDate - StartDate;
                progress.Dispose();
                Console.WriteLine($"[########################################]  100%   (Duration: {taskDuration})");
                Console.WriteLine();
                //Console.WriteLine($"End of Finding All Data on {EndDate.ToFa("yyyy-MM-dd").ToString()} {EndDate.ToString("HH:mm:ss")}");
                //Console.WriteLine();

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

            return result;
        }
        #endregion

        #region Methods
        private async Task<bool> RunCalculatorAsync(List<List<object>> filteredValues)
        {
            DateTime StartDate = DateTime.Now;
            Console.WriteLine();
            Console.WriteLine();
            Console.WriteLine($"Start of Calculate and Save to Google Sheets Price on {StartDate.ToFa("yyyy-MM-dd").ToString()} {StartDate.ToString("HH:mm:ss")}");
            Console.WriteLine();
            Console.WriteLine();

            bool result = false;

            var progress = new ProgressBar();
            int index = 0;
            var totalTasks = filteredValues.Count + 1;

            try
            {
                List<SnappShopExcelModel> excelList = new List<SnappShopExcelModel>();

                foreach (var data in filteredValues)
                {

                    Dictionary<Shop, PriceModel?>? priceList = await _price.GetPriceListFromCacheAsync(data);
                    if (priceList != null)
                    {
                        Dictionary<Shop, string> productLinks = new Dictionary<Shop, string>();
                        foreach (KeyValuePair<Shop, PriceModel?> entry in priceList)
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
                            if (priceList.Keys.Contains(Shop.SnappShop))
                            {
                                var product = priceList[Shop.SnappShop];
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

                            SnappShopExcelModel excel = new SnappShopExcelModel
                            {
                                Id = data[_settings.GoogleSheet.ColumnIndex.SnappShopId].ToString(),
                                ProductTitle = productName,
                                SellerCode = "",
                                ProductCode = int.Parse(data[_settings.GoogleSheet.ColumnIndex.SnappShopProductCode].ToString()),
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
                    progress.Report((double)((index * 100) / totalTasks) / 100);
                    index++;
                }

                if (excelList != null && excelList.Count > 0)
                {
                    // Save to Google Sheet
                    string sheetTitle = $"{DateTime.Now.ToFa("yyyy-MM-dd").ToString()}_{DateTime.Now.ToString("HH-mm-ss")}";
                    var body = SnappShopPriceExcelMapper.MapToRangeData(items: excelList, withHeader: true);
                    string sheetSpreadId = _settings.Calculator.SnappShop.SpreadId;
                    result = await SendDataToGoogleSheetAsync(sheetSpreadId, sheetTitle, body);
                }
                progress.Report((double)((index * 100) / totalTasks) / 100);
            }
            catch (Exception ex)
            {
                var msg = ex.Message;
                if (ex.InnerException != null && !string.IsNullOrEmpty(ex.InnerException.Message))
                {
                    msg += $", Inner: {ex.InnerException.Message}";
                }
                _logger.Error($"{GetThis()}: {msg}");

                Console.WriteLine(msg);

                result = false;
            }
            DateTime EndDate = DateTime.Now;
            var taskDuration = EndDate - StartDate;
            progress.Dispose();
            Console.WriteLine("[########################################]  100%");
            Console.WriteLine("Done!");

            Console.WriteLine();
            Console.WriteLine();
            Console.WriteLine($"End of Calculate and Save to Google Sheets Price on {EndDate.ToFa("yyyy-MM-dd").ToString()} {EndDate.ToString("HH:mm:ss")} (Duration: {taskDuration})");

            Console.WriteLine();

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

                Console.WriteLine(msg);

                result = false;
            }

            return result;
        }

        private async Task<bool> RunQaModeAsync(List<List<object>> filteredValues)
        {
            DateTime StartDate = DateTime.Now;
            Console.WriteLine();
            Console.WriteLine();
            Console.WriteLine($"Start of Calculate For QA Mode at {StartDate.ToFa("yyyy-MM-dd").ToString()} {StartDate.ToString("HH:mm:ss")}");
            Console.WriteLine();
            Console.WriteLine();

            bool result = false;

            var progress = new ProgressBar();
            int index = 1;
            var totalTasks = filteredValues.Count + 1;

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

                    progress.Report((double)((index * 100) / totalTasks) / 100);
                    index++;
                }

                if (excelList != null && excelList.Count > 0)
                {
                    // Save to Google Sheet
                    string sheetTitle = $"QA_{DateTime.Now.ToFa("yyyy-MM-dd").ToString()}_{DateTime.Now.ToString("HH-mm-ss")}";
                    var body = QaMapper.MapToRangeData(items: excelList, withHeader: true);
                    string sheetSpreadId = _settings.Calculator.SnappShop.SpreadId;
                    result = await SendDataToGoogleSheetAsync(sheetSpreadId, sheetTitle, body);
                }
                progress.Report((double)((index * 100) / totalTasks) / 100);
            }
            catch (Exception ex)
            {
                var msg = ex.Message;
                if (ex.InnerException != null && !string.IsNullOrEmpty(ex.InnerException.Message))
                {
                    msg += $", Inner: {ex.InnerException.Message}";
                }
                _logger.Error($"{GetThis()}: {msg}");

                Console.WriteLine(msg);

                result = false;
            }
            DateTime EndDate = DateTime.Now;
            var taskDuration = EndDate - StartDate;
            progress.Dispose();
            Console.WriteLine("[########################################]  100%");
            Console.WriteLine("Done!");

            Console.WriteLine();
            Console.WriteLine();
            Console.WriteLine($"End of Calculate For QA Mode at {EndDate.ToFa("yyyy-MM-dd").ToString()} {EndDate.ToString("HH:mm:ss")} (Duration: {taskDuration})");

            Console.WriteLine();

            return result;
        }

        private async Task<bool> RunQaModeWithCalculateAsync(List<List<object>> filteredValues)
        {
            DateTime StartDate = DateTime.Now;
            Console.WriteLine();
            Console.WriteLine();
            Console.WriteLine($"Start of Calculate For QA Mode at {StartDate.ToFa("yyyy-MM-dd").ToString()} {StartDate.ToString("HH:mm:ss")}");
            Console.WriteLine();
            Console.WriteLine();

            bool result = false;

            var progress = new ProgressBar();
            int index = 1;
            var totalTasks = filteredValues.Count + 1;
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

                    progress.Report((double)((index * 100) / totalTasks) / 100);
                    index++;
                }

                if (excelList != null && excelList.Count > 0)
                {
                    // Save to Google Sheet
                    string sheetTitle = $"QaWithCalculate_{DateTime.Now.ToFa("yyyy-MM-dd").ToString()}_{DateTime.Now.ToString("HH-mm-ss")}";
                    var body = QaMapper.MapToRangeDataWithCalculate(items: excelList, withHeader: true);
                    string sheetSpreadId = _settings.Calculator.SnappShop.SpreadId;
                    result = await SendDataToGoogleSheetAsync(sheetSpreadId, sheetTitle, body);
                }
                progress.Report((double)((index * 100) / totalTasks) / 100);
            }
            catch (Exception ex)
            {
                var msg = ex.Message;
                if (ex.InnerException != null && !string.IsNullOrEmpty(ex.InnerException.Message))
                {
                    msg += $", Inner: {ex.InnerException.Message}";
                }
                _logger.Error($"{GetThis()}: {msg}");

                Console.WriteLine(msg);

                result = false;
            }
            DateTime EndDate = DateTime.Now;
            var taskDuration = EndDate - StartDate;
            progress.Dispose();
            Console.WriteLine("[########################################]  100%");
            Console.WriteLine("Done!");

            Console.WriteLine();
            Console.WriteLine();
            Console.WriteLine($"End of Calculate For QA Mode at {EndDate.ToFa("yyyy-MM-dd").ToString()} {EndDate.ToString("HH:mm:ss")} (Duration: {taskDuration})");

            Console.WriteLine();

            return result;
        }

        private async Task<bool> RunBoxCalculatorAsync(List<List<object>> filteredValues)
        {
            DateTime StartDate = DateTime.Now;
            Console.WriteLine();
            Console.WriteLine();
            //Console.WriteLine($"Start of Calculate and Save to Google Sheets Price at {StartDate.ToFa("yyyy-MM-dd").ToString()} {StartDate.ToString("HH:mm:ss")}");
            Console.Write("Calculate and Save data in ");
            bool saveToGoogle = false;
            if (_settings.Calculator.Convertor == Convertor.GoogleSheet || _settings.Calculator.Convertor == Convertor.GoogleSheet_Excel)
            {
                Console.ForegroundColor = ConsoleColor.Blue; Console.Write("G");
                Console.ForegroundColor = ConsoleColor.Red; Console.Write("O");
                Console.ForegroundColor = ConsoleColor.Yellow; Console.Write("O");
                Console.ForegroundColor = ConsoleColor.Blue; Console.Write("G");
                Console.ForegroundColor = ConsoleColor.Green; Console.Write("L");
                Console.ForegroundColor = ConsoleColor.Red; Console.Write("E");
                Console.ForegroundColor = ConsoleColor.White;
                Console.ResetColor();
                Console.Write(" Sheet");
                saveToGoogle = true;
            }
            if (_settings.Calculator.Convertor == Convertor.Excel || _settings.Calculator.Convertor == Convertor.GoogleSheet_Excel)
            {
                if (saveToGoogle)
                {
                    Console.ForegroundColor = ConsoleColor.White;
                    Console.ResetColor();
                    Console.Write(" and ");
                }
                Console.ForegroundColor = ConsoleColor.Green;
                Console.Write("Excel");
                Console.ForegroundColor = ConsoleColor.White;
                Console.ResetColor();
                Console.Write(" File");
            }
            Console.Write(" ...");
            Console.WriteLine();
            Console.WriteLine();

            bool result = false;
            List<string> downloadPath = new();

            var progress = new ProgressBar();
            int index = 0;
            var totalTasks = filteredValues.Count + 1;

            try
            {
                List<SnappShopExcelModel> excelList = new List<SnappShopExcelModel>();
                foreach (var data in filteredValues)
                {
                    try
                    {
                        //if (data[_settings.GoogleSheet.ColumnIndex.SnappShopId].ToString() == "X9OW9K") {}
                        Dictionary<Shop, PriceModel?>? priceList = await _price.GetPriceListFromCacheAsync(data);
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
                                            string productName = "";
                                            if (priceList.Keys.Contains(Shop.SnappShop))
                                            {
                                                var product = priceList[Shop.SnappShop];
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

                                            int productCode = (data[_settings.GoogleSheet.ColumnIndex.SnappShopProductCode] != null) ?
                                                                 int.Parse(data[_settings.GoogleSheet.ColumnIndex.SnappShopProductCode].ToString()) :
                                                                 0;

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

                        progress.Report((double)((index * 100) / totalTasks) / 100);
                        index++;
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
                progress.Report((double)((index * 100) / totalTasks) / 100);
            }
            catch (Exception ex)
            {
                var msg = ex.Message;
                if (ex.InnerException != null && !string.IsNullOrEmpty(ex.InnerException.Message))
                {
                    msg += $", Inner: {ex.InnerException.Message}";
                }
                _logger.Error($"{GetThis()}: {msg}");

                Console.WriteLine(msg);

                result = false;
            }
            DateTime EndDate = DateTime.Now;
            var taskDuration = EndDate - StartDate;
            progress.Dispose();
            Console.WriteLine($"[########################################]  100%   (Duration: {taskDuration})");
            //Console.WriteLine("Done!");

            Console.WriteLine();
            Console.WriteLine();
            //Console.WriteLine();
            //Console.WriteLine($"End of Calculate and Save to Google Sheets Price at {EndDate.ToFa("yyyy-MM-dd").ToString()} {EndDate.ToString("HH:mm:ss")} (Duration: {taskDuration})");
            //Console.WriteLine();

            if (downloadPath.Count > 0)
            {
                Console.WriteLine("You can find all the data on :");
                Console.WriteLine();
                int row = 1;
                foreach (var path in downloadPath)
                {
                    Console.ForegroundColor = ConsoleColor.DarkGray;
                    Console.Write($" * ");
                    if (downloadPath.Count > 1)
                    {
                        Console.ForegroundColor = ConsoleColor.DarkGray;
                        Console.Write($"{row} ");
                        row++;
                    }
                    Console.ForegroundColor = ConsoleColor.White;
                    Console.ResetColor();
                    Console.WriteLine(path);
                }
                Console.WriteLine();
            }


            return result;
        }

        private async Task<bool> RunAllSiteAsync(List<List<object>> filteredValues)
        {
            DateTime StartDate = DateTime.Now;
            Console.WriteLine();
            Console.WriteLine();
            Console.Write("Calculate and Save data in ");
            Console.ForegroundColor = ConsoleColor.Blue; Console.Write("G");
            Console.ForegroundColor = ConsoleColor.Red; Console.Write("O");
            Console.ForegroundColor = ConsoleColor.Yellow; Console.Write("O");
            Console.ForegroundColor = ConsoleColor.Blue; Console.Write("G");
            Console.ForegroundColor = ConsoleColor.Green; Console.Write("L");
            Console.ForegroundColor = ConsoleColor.Red; Console.Write("E");
            Console.ForegroundColor = ConsoleColor.White;
            Console.ResetColor();
            Console.Write(" Sheet");
            Console.Write(" ...");
            Console.WriteLine();
            Console.WriteLine();


            bool result = false;
            IList<IList<object>> excelList = new List<IList<object>>();

            var progress = new ProgressBar();
            int index = 0;
            var totalTasks = filteredValues.Count + 1;

            try
            {
                foreach (var data in filteredValues)
                {
                    Dictionary<Shop, PriceModel?>? priceList = await _price.GetPriceListFromCacheAsync(data);
                    if (priceList != null)
                    {
                        _settings.Calculator.SnappShop.Commission = 0;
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
                                            foreach (KeyValuePair<Shop, PriceModel?> entry in priceList)
                                            {
                                                if (entry.Key != Shop.SnappShop)
                                                {
                                                    lst.Add($"{entry.Key.ToString()} Link");
                                                    lst.Add($"{entry.Key.ToString()} Price");
                                                }
                                            }
                                            excelList.Add(lst);
                                            result = true;
                                        }

                                        string productName = "";
                                        if (priceList.Keys.Contains(Shop.SnappShop))
                                        {
                                            var product = priceList[Shop.SnappShop];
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

                                        var snappShopPrice = priceList[Shop.SnappShop].ProductPrice;

                                        IList<object> list = new List<object>();
                                        list.Add(productName);
                                        list.Add(link);
                                        list.Add(priceAfterDiscount);
                                        list.Add(snappShopPrice);
                                        foreach (KeyValuePair<Shop, PriceModel?> entry in priceList)
                                        {
                                            if (entry.Key != Shop.SnappShop)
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
                    progress.Report((double)((index * 100) / totalTasks) / 100);
                    index++;
                }

                string title = "";
                if (excelList.Count > 0)
                {
                    var calculator = _settings.Calculator;
                    title = $"All_Profit_{_settings.Calculator.MinimumProfitPercentage}%_Commission_{_settings.Calculator.SnappShop.Commission}%_{DateTime.Now.ToFa("yyyy-MM-dd").ToString()}_{DateTime.Now.ToString("HH-mm-ss")}";
                    await SendDataToGoogleSheetAsync(calculator.SnappShop.SpreadId, title, excelList);
                }
                progress.Report((double)((index * 100) / totalTasks) / 100);

                DateTime EndDate = DateTime.Now;
                var taskDuration = EndDate - StartDate;
                progress.Dispose();
                Console.WriteLine($"[########################################]  100%   (Duration: {taskDuration})");

                Console.WriteLine();
                Console.WriteLine();

                if (excelList.Count > 0)
                {
                    Console.WriteLine("You can find all the data on :");
                    Console.WriteLine();
                    Console.WriteLine($"Google Sheet:  (Viravin - SnappShop Price List) and Sheet Title:  ({title})");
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

                Console.WriteLine(msg);

                result = false;
            }

            return result;
        }
        #endregion
    }
}