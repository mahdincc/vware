using Crawler.Core;
using Crawler.Creators;
using Crawler.Provider;
using Domains.Enums;
using Domains.Models.Crawler;
using Domains.ViewModels;
using Domains.ViewModels.TapsiShop;
using GiliX.Common;
using Google.Apis.Sheets.v4;
using Microsoft.Extensions.Options;
using OpenQA.Selenium.Chrome;
using Serilog;
using System.Globalization;
using System.Net;
using System.Net.Http;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using Viravin.TapsiShop.Service.Cache;
using Viravin.TapsiShop.Service.Core;
using Viravin.TapsiShop.Service.Domain;
using Viravin.TapsiShop.Service.Helper;
using Viravin.TapsiShop.Service.Options;
using ILogger = Serilog.ILogger;

namespace Viravin.TapsiShop.Service
{
    public class Worker //: BackgroundService
    {
        #region Fields and Variables
        //private readonly IHostApplicationLifetime _hostApplicationLifetime;
        private readonly SettingsViewModel _settings;
        private static readonly ILogger _logger = Log.ForContext<Worker>();
        private SpreadsheetsResource.ValuesResource _googleSheetValues;
        //private readonly CommandLineArgs _commandLineArgs;
        private readonly CacheService _cache;
        private readonly IOptions<TapsiIndependentPriceOptions> _independentOptions;
        private readonly IOptions<TapsiPricingOptions> _pricingOptions;
        private readonly ITapsiSupplierPriceProvider _supplierPriceProvider;
        private readonly TapsiTokenManager _tokenManager;
        private readonly IHttpClientFactory _httpClientFactory;

        private ChromeDriver Driver
        {
            get
            {
                var chromeOption = new ChromeOptions();
                if (!_settings.ShowChrome)
                {
                    chromeOption.AddArguments("headless");
                }
                chromeOption.PageLoadStrategy = OpenQA.Selenium.PageLoadStrategy.Default;
                chromeOption.PlatformName = "windows";
                chromeOption.BrowserVersion = "stable";
                //chromeOption.BinaryLocation = "D:\\TestProjects\\chrome-headless-shell-win64\\chrome-headless-shell.exe";
                //chromeOption.AddArguments("headless");
                chromeOption.AddArguments(new List<string>() { "no-sandbox", "disable-gpu" });
                chromeOption.AddArguments("disable-infobars");
                chromeOption.AddExcludedArgument("enable-automation");
                chromeOption.AddAdditionalChromeOption("useAutomationExtension", false);
                chromeOption.Proxy = null;
                chromeOption.AddArguments("--disable-logging");
                chromeOption.AddArguments("--silent");
                chromeOption.AddArguments("--log-level=3");

                var chromeService = ChromeDriverService.CreateDefaultService();
                chromeService.EnableVerboseLogging = false;
                chromeService.DisableBuildCheck = false;
                chromeService.SuppressInitialDiagnosticInformation = true;
                chromeService.HideCommandPromptWindow = true;
                return new ChromeDriver(chromeService, chromeOption);
            }
        }
        #endregion

        #region Constructor
        public Worker(
            GoogleSheetsHelper googleSheetsHelper,
            IOptions<SettingsViewModel> settings,
            CacheService cache,
            IOptions<TapsiIndependentPriceOptions> independentOptions,
            IOptions<TapsiPricingOptions> pricingOptions,
            ITapsiSupplierPriceProvider supplierPriceProvider,
            TapsiTokenManager tokenManager,
            IHttpClientFactory httpClientFactory)
        {
            //, CommandLineArgs commandLineArgs
            //IHostApplicationLifetime hostApplicationLifetime,
            _googleSheetValues = googleSheetsHelper.Service.Spreadsheets.Values;
            _settings = settings.Value;
            //_hostApplicationLifetime = hostApplicationLifetime;
            //_commandLineArgs = commandLineArgs;
            _cache = cache;
            _independentOptions = independentOptions;
            _pricingOptions = pricingOptions;
            _supplierPriceProvider = supplierPriceProvider;
            _tokenManager = tokenManager;
            _httpClientFactory = httpClientFactory;
        }
        #endregion

        #region Hellper
        public string GetThis([System.Runtime.CompilerServices.CallerMemberName] string memberName = "")
        {
            return this.GetType().FullName + "." + memberName + "()";
        }

        public string ReverseStringWithNumbers(string input)
        {
            // Use regex to find all numbers in the string
            var matches = Regex.Matches(input, @"\d+");
            string reversed = Regex.Replace(input, @"\d", ""); // Remove all numbers
            char[] reversedArray = reversed.ToCharArray();
            Array.Reverse(reversedArray);
            reversed = new string(reversedArray);

            // Insert the numbers back into their original positions
            foreach (Match match in matches)
            {
                reversed = reversed.Insert(match.Index, match.Value);
            }

            return reversed;
        }

        private bool IsStatusOk(List<object> row, int statusIndex)
        {
            if (statusIndex < 0 || statusIndex >= row.Count)
            {
                return false;
            }

            var statusValue = row[statusIndex]?.ToString()?.Trim();
            return !string.IsNullOrEmpty(statusValue) && statusValue.Equals("ok", StringComparison.OrdinalIgnoreCase);
        }

        private bool HasValidSnappLink(List<object> row, int snappLinkIndex)
        {
            if (snappLinkIndex < 0 || snappLinkIndex >= row.Count)
            {
                return false;
            }

            var linkValue = row[snappLinkIndex]?.ToString()?.Trim();
            if (string.IsNullOrEmpty(linkValue))
            {
                return false;
            }

            return !linkValue.Equals("#n/a", StringComparison.OrdinalIgnoreCase);
        }

        private bool TryGetSku(List<object> row, out string sku)
        {
            sku = string.Empty;
            var index = _settings.TapsiShopSkuColumn;
            if (index < 0 || index >= row.Count)
            {
                return false;
            }

            sku = row[index]?.ToString()?.Trim() ?? string.Empty;
            return !string.IsNullOrWhiteSpace(sku);
        }

        private bool TryParseDecimalValue(string? value, out decimal number)
        {
            number = 0m;
            if (string.IsNullOrWhiteSpace(value))
            {
                return false;
            }

            var sanitized = value.Replace(",", string.Empty).Replace("٫", ".").Trim();
            if (decimal.TryParse(sanitized, NumberStyles.Any, CultureInfo.InvariantCulture, out number))
            {
                return true;
            }

            return decimal.TryParse(sanitized, NumberStyles.Any, CultureInfo.CurrentCulture, out number);
        }

        private (decimal PriceRial, decimal SpecialPriceRial)? CalculateIndependentTapsiPrice(
            decimal basePriceRial,
            string sku,
            int rowIndex)
        {
            var options = _independentOptions.Value;

            var margin = basePriceRial * options.DefaultMarginPercent / 100m;
            var commission = basePriceRial * options.CommissionPercent / 100m;

            var subtotal = basePriceRial + margin + commission + options.ShippingCostRial;

            decimal step = options.RoundingStepRial <= 0 ? 1 : options.RoundingStepRial;
            var roundedRial = Math.Ceiling(subtotal / step) * step;

            var specialPriceRial = roundedRial;
            var priceRial = specialPriceRial;

            _logger.Information(
                "Tapsi independent pricing: SKU {Sku}, Row {Row}, BaseRial {BaseRial}, MarginPercent {MarginPercent}, CommissionPercent {CommissionPercent}, ShippingRial {ShippingRial}, RoundedRial {RoundedRial}, PriceRial {PriceRial}, SpecialPriceRial {SpecialPriceRial}",
                sku,
                rowIndex,
                basePriceRial,
                options.DefaultMarginPercent,
                options.CommissionPercent,
                options.ShippingCostRial,
                roundedRial,
                priceRial,
                specialPriceRial);

            return (priceRial, specialPriceRial);
        }

        private decimal? CalculateCalculatorFinalPrice(
            decimal minSupplierPriceRial,
            string sku)
        {
            if (minSupplierPriceRial <= 0)
            {
                return null;
            }

            var options = _pricingOptions.Value;
            var minProfit = options.MinProfitPercent / 100m;
            var commission = options.CommissionPercent / 100m;
            var fixedCost = options.FixedCostRial;
            var roundingStep = options.RoundingStepRial <= 0 ? 10m : options.RoundingStepRial;
            roundingStep = Math.Max(10m, roundingStep);

            var denominator = 1 - commission;
            if (denominator <= 0)
            {
                _logger.Error(
                    "Tapsi calculator pricing: invalid commission percent {CommissionPercent} for SKU {Sku}.",
                    options.CommissionPercent,
                    sku);
                return null;
            }

            var raw = (minSupplierPriceRial * (1 + minProfit) + fixedCost) / denominator;
            var rounded = Math.Ceiling(raw / roundingStep) * roundingStep;

            _logger.Information(
                "Tapsi calculator pricing: SKU {Sku}, MinSupplierPriceRial {MinSupplierPriceRial}, MinProfitPercent {MinProfitPercent}, CommissionPercent {CommissionPercent}, FixedCostRial {FixedCostRial}, RoundingStepRial {RoundingStepRial}, FinalPriceRial {FinalPriceRial}",
                sku,
                minSupplierPriceRial,
                options.MinProfitPercent,
                options.CommissionPercent,
                options.FixedCostRial,
                roundingStep,
                rounded);

            return rounded;
        }
        #endregion

        public async Task StartAsync(CommandLineArgs dataArg)
        {
            //// Filter products where the Code is in the codes list
            //var filteredProducts = products.Where(product => codes.Contains(product.Code)).ToList();

            if (dataArg.Type == Domain.Type.UpdateCount)
            {
                await SetCustomProductCountAsync(dataArg);
                return;
            }

            int updatedCount = 0;
            int processedRows = 0;
            int skippedRows = 0;
            int failedRows = 0;
            var independentMode = _independentOptions.Value.Enabled;
            var calculatorMode = _pricingOptions.Value.Enabled;

            _logger.Information(
                "Tapsi price update started. CalculatorMode={CalculatorMode}, IndependentMode={IndependentMode}, BasePriceColumnIndex={BasePriceColumnIndex}",
                calculatorMode,
                independentMode,
                _independentOptions.Value.BasePriceColumnIndex);

            List<Dictionary<ReturnType, List<string>>> messageList = new List<Dictionary<ReturnType, List<string>>>();

            Console.BackgroundColor = ConsoleColor.Blue;
            Console.ForegroundColor = ConsoleColor.White;

            var progress = new ProgressBar();

            List<List<object>>? dataList = await GetGoogleSheetDataAsync();
            if (dataList != null)
            {
                var snappShopIdIndex = _settings.SnappshopLinkColumn;
                var statusIndex = _settings.StatusColumn;
                var rowsWithIndex = dataList
                    .Select((row, idx) => new { Row = row, RowIndex = idx + 1 })
                    .ToList();

                var statusOkRows = rowsWithIndex
                    .Skip(1)
                    .Where(q => IsStatusOk(q.Row, statusIndex))
                    .Select(q => (q.Row, q.RowIndex))
                    .ToList();

                if (calculatorMode)
                {
                    var filteredRows = statusOkRows
                        .Where(q => _settings.TapsiShopSkuColumn >= 0
                                    && _settings.TapsiShopSkuColumn < q.Row.Count
                                    && !string.IsNullOrWhiteSpace(q.Row[_settings.TapsiShopSkuColumn]?.ToString()?.Trim()))
                        .ToList();

                    int index = 1;
                    var totalTasks = filteredRows.Count == 0 ? 1 : filteredRows.Count;

                    for (int i = 0; i < filteredRows.Count; i += 30)
                    {
                        List<product> products = new List<product>();
                        var batch = filteredRows.Skip(i).Take(30).ToList();

                        foreach (var (row, rowIndexValue) in batch)
                        {
                            if (!TryGetSku(row, out var tapsiSku))
                            {
                                _logger.Warning("Tapsi calculator pricing: missing SKU at row {Row}. Skipping.", rowIndexValue);
                                skippedRows++;
                                progress.Report((double)((index * 100) / totalTasks) / 100);
                                index++;
                                continue;
                            }

                            var minSupplierPrice = await _supplierPriceProvider.GetMinSupplierPriceRialAsync(tapsiSku);
                            if (!minSupplierPrice.HasValue || minSupplierPrice.Value <= 0)
                            {
                                _logger.Warning(
                                    "Tapsi calculator pricing: missing supplier price for SKU {Sku} at row {Row}. Skipping.",
                                    tapsiSku,
                                    rowIndexValue);
                                skippedRows++;
                                progress.Report((double)((index * 100) / totalTasks) / 100);
                                index++;
                                continue;
                            }

                            var finalPrice = CalculateCalculatorFinalPrice(minSupplierPrice.Value, tapsiSku);
                            if (!finalPrice.HasValue || finalPrice.Value <= 0)
                            {
                                skippedRows++;
                                progress.Report((double)((index * 100) / totalTasks) / 100);
                                index++;
                                continue;
                            }

                            var finalPriceLong = (long)decimal.Round(finalPrice.Value, 0, MidpointRounding.AwayFromZero);

                            var product = new product
                            {
                                id = tapsiSku,
                                stock = _settings.TapsiShopStock,
                                price = finalPriceLong,
                                specialprice = finalPriceLong
                            };

                            products.Add(product);
                            updatedCount++;
                            processedRows++;

                            progress.Report((double)((index * 100) / totalTasks) / 100);
                            index++;
                        }

                        if (products.Count > 0)
                        {
                            var tapsiProduct = new TapsiProductViewModel
                            {
                                products = products
                            };
                            var rtn = await UpdateProductAsync(tapsiProduct);
                            messageList.Add(rtn);
                        }
                    }
                }
                else
                {
                    IEnumerable<(List<object> Row, int RowIndex)> query = statusOkRows;

                    if (!independentMode)
                    {
                        query = query
                            .Where(q => HasValidSnappLink(q.Row, snappShopIdIndex));
                    }

                    var filteredRows = query.ToList();

                    int index = 1;
                    var totalTasks = filteredRows.Count == 0 ? 1 : filteredRows.Count;

                    bool isCacheLoaded = true;
                    if (!independentMode)
                    {
                        _cache.ClearAll();
                        isCacheLoaded = await FillingCacheAsync(filteredRows.Select(q => q.Row).ToList());
                    }

                    if (isCacheLoaded)
                    {
                        for (int i = 0; i < filteredRows.Count; i += 30)
                        {
                            List<product> products = new List<product>();
                            ChromeDriver? driver = null;
                            if (!independentMode)
                            {
                                driver = Driver;
                                driver.Manage().Window.Size = new System.Drawing.Size(1920, 1080);
                            }
                            var newList = filteredRows.Skip(i).Take(30).ToList();
                            foreach (var (row, rowIndexValue) in newList)
                            {
                                product product = new product();
                                var tapsiSku = row[_settings.TapsiShopSkuColumn]?.ToString().Trim() ?? string.Empty;
                                if (tapsiSku.IsNullOrEmpty())
                                {
                                    _logger.Warning("Tapsi pricing: missing SKU at row {Row}. Skipping.", rowIndexValue);
                                    skippedRows++;
                                    progress.Report((double)((index * 100) / totalTasks) / 100);
                                    index++;
                                    continue;
                                }

                                bool productAdded = false;

                                if (independentMode)
                                {
                                    var basePriceColumnIndex = _independentOptions.Value.BasePriceColumnIndex;
                                    if (!basePriceColumnIndex.HasValue || basePriceColumnIndex.Value < 0 || basePriceColumnIndex.Value >= row.Count)
                                    {
                                        _logger.Warning(
                                            "Tapsi independent pricing: missing or invalid base price for SKU {Sku} at row {Row}. Skipping.",
                                            tapsiSku,
                                            rowIndexValue);
                                        skippedRows++;
                                        progress.Report((double)((index * 100) / totalTasks) / 100);
                                        index++;
                                        continue;
                                    }

                                    var basePriceValue = row[basePriceColumnIndex.Value]?.ToString();
                                    if (!TryParseDecimalValue(basePriceValue, out var basePriceRial))
                                    {
                                        _logger.Warning(
                                            "Tapsi independent pricing: missing or invalid base price for SKU {Sku} at row {Row}. Skipping.",
                                            tapsiSku,
                                            rowIndexValue);
                                        skippedRows++;
                                        progress.Report((double)((index * 100) / totalTasks) / 100);
                                        index++;
                                        continue;
                                    }

                                    var priceResult = CalculateIndependentTapsiPrice(basePriceRial, tapsiSku, rowIndexValue);
                                    if (priceResult == null)
                                    {
                                        skippedRows++;
                                        progress.Report((double)((index * 100) / totalTasks) / 100);
                                        index++;
                                        continue;
                                    }

                                    product.price = (long)priceResult.Value.PriceRial;
                                    product.specialprice = (long)priceResult.Value.SpecialPriceRial;
                                    product.id = tapsiSku;
                                    product.stock = _settings.TapsiShopStock;
                                    productAdded = true;
                                }
                                else
                                {
                                    var snappLink = row[_settings.SnappshopLinkColumn]?.ToString().Trim() ?? string.Empty;
                                    var snappColor = row[_settings.SnappshopColorColumn]?.ToString().Trim() ?? string.Empty;

                                    if (snappLink.IsNullOrEmpty() || snappColor.IsNullOrEmpty())
                                    {
                                        _logger.Warning("Tapsi legacy pricing: missing SnappShop data for SKU {Sku} at row {Row}. Skipping.", tapsiSku, rowIndexValue);
                                        skippedRows++;
                                        progress.Report((double)((index * 100) / totalTasks) / 100);
                                        index++;
                                        continue;
                                    }

                                    var price = GetDataAsync(snappLink, snappColor);
                                    if (price > 0)
                                    {
                                        switch (_settings.PriceBalanceType)
                                        {
                                            case PriceBalanceType.Minus:
                                                price = price - (price * (_settings.PriceBalancePercentage / 100));
                                                break;
                                            case PriceBalanceType.Sum:
                                                price = price * (1 + (_settings.PriceBalancePercentage / 100));
                                                break;
                                        }

                                        product.specialprice = price * 10;
                                        product.price = (long)(product.specialprice * decimal.Parse(_settings.TapsiShopSpecialPriceRate));
                                        product.id = tapsiSku;
                                        product.stock = _settings.TapsiShopStock;
                                        productAdded = true;
                                    }
                                    else
                                    {
                                        skippedRows++;
                                        progress.Report((double)((index * 100) / totalTasks) / 100);
                                        index++;
                                        continue;
                                    }
                                }

                                if (productAdded)
                                {
                                    products.Add(product);
                                    updatedCount++;
                                    processedRows++;
                                }

                                progress.Report((double)((index * 100) / totalTasks) / 100);
                                index++;
                            }

                            if (driver != null)
                            {
                                driver.Close();
                            }

                            if (products.Count > 0)
                            {
                                TapsiProductViewModel tapsiProduct = new TapsiProductViewModel();
                                tapsiProduct.products = products;
                                var rtn = await UpdateProductAsync(tapsiProduct);
                                messageList.Add(rtn);
                            }
                        }
                    }
                }
            }
            Console.ResetColor();
            progress.Dispose();
            //Console.WriteLine("[########################################]  100%");
            Console.BackgroundColor = ConsoleColor.Black;
            Console.ForegroundColor = ConsoleColor.White;
            Console.ResetColor();
            Console.BackgroundColor = ConsoleColor.Blue;
            Console.ForegroundColor = ConsoleColor.White;
            Console.WriteLine("Done!");
            Console.ResetColor();
            Console.WriteLine();
            Console.Write("Checked ");
            Console.BackgroundColor = ConsoleColor.Yellow;
            Console.ForegroundColor = ConsoleColor.Black;
            Console.Write(" " + updatedCount.ToString() + " ");
            Console.ResetColor();
            Console.Write(" Product(s).");
            if (messageList.Count > 0)
            {
                List<string> successList = new List<string>();
                List<string> failureList = new List<string>();
                foreach (var message in messageList)
                {
                    foreach (KeyValuePair<ReturnType, List<string>> entry in message)
                    {
                        // do something with entry.Value or entry.Key
                        if (entry.Key.Equals(ReturnType.Success))
                        {
                            foreach (var item in entry.Value)
                            {
                                successList.Add(item);
                            }
                        }
                        if (entry.Key.Equals(ReturnType.Failure))
                        {
                            foreach (var item in entry.Value)
                            {
                                failureList.Add(item);
                            }
                        }
                    }
                }
                if (successList.Count > 0)
                {
                    Console.WriteLine();
                    Console.WriteLine();
                    Console.ForegroundColor = ConsoleColor.Green;
                    Console.WriteLine($"Succes List ({successList.Count.ToString()}): ");
                    Console.BackgroundColor = ConsoleColor.Black;
                    Console.ForegroundColor = ConsoleColor.White;
                    Console.ResetColor();
                    Console.WriteLine();
                    Console.WriteLine(string.Format(" {0,-20}     | {1,-16} | {2,-16} | {3}", "            SKU ", "   Old Price ", "   New Price ", "   New Stock"));
                    Console.WriteLine();
                    foreach (var item in successList)
                    {
                        Console.ForegroundColor = ConsoleColor.Green;
                        Console.Write("  *  ");
                        Console.ResetColor();
                        Console.WriteLine(item);
                    }
                }

                failedRows = failureList.Count;

                if (failureList.Count > 0)
                {
                    Console.WriteLine();
                    Console.WriteLine();
                    Console.ForegroundColor = ConsoleColor.Red;
                    Console.WriteLine($"Failure List ({failureList.Count.ToString()}): ");
                    Console.BackgroundColor = ConsoleColor.Black;
                    Console.ForegroundColor = ConsoleColor.White;
                    Console.ResetColor();
                    Console.WriteLine();
                    Console.WriteLine(string.Format(" {0,-20}     | {1,-16} | {2,-16} | {3}", "            SKU ", "   Old Price ", "   New Price ", "   Error Message"));
                    foreach (var item in failureList)
                    {
                        Console.ForegroundColor = ConsoleColor.Red;
                        Console.Write("  *  ");
                        Console.ResetColor();
                        Console.WriteLine(item);
                    }
                }
            }

            _logger.Information(
                "Tapsi price update finished. CalculatorMode={CalculatorMode}, ProcessedRows={ProcessedRows}, SkippedRows={SkippedRows}, FailedRows={FailedRows}",
                calculatorMode,
                processedRows,
                skippedRows,
                failedRows);

            await ReturnMenuQuit();
        }

        private async Task<Dictionary<ReturnType, List<string>>> UpdateProductAsync(TapsiProductViewModel tapsiProduct)
        {
            Dictionary<ReturnType, List<string>> messageList = new Dictionary<ReturnType, List<string>>();
            List<string> errorMessageList = new List<string>();
            List<string> successMessageList = new List<string>();
            try
            {
                var response = await SendProductUpdateAsync(tapsiProduct, await _tokenManager.GetValidTokenAsync());
                if (response.StatusCode == HttpStatusCode.Unauthorized || response.StatusCode == HttpStatusCode.Forbidden)
                {
                    _logger.Warning("Tapsi update returned {StatusCode}. Attempting token refresh.", response.StatusCode);
                    response.Dispose();
                    await _tokenManager.HandleUnauthorizedAsync();
                    response = await SendProductUpdateAsync(tapsiProduct, await _tokenManager.GetValidTokenAsync());
                }

                using (response)
                {
                    var responseBody = await response.Content.ReadAsStringAsync();

                    if (!response.IsSuccessStatusCode)
                    {
                        _logger.Error("Tapsi product update failed with status {StatusCode}. Body: {Body}", response.StatusCode, responseBody);
                        errorMessageList.Add($"Request failed: {(int)response.StatusCode} {response.StatusCode} - {responseBody}");
                    }
                    else
                    {
                    TapsiResultViewModel? result = JsonSerializer.Deserialize<TapsiResultViewModel>(responseBody, new JsonSerializerOptions { PropertyNameCaseInsensitive = true });

                    if (result?.Data?.Data == null)
                    {
                        _logger.Error("Tapsi product update response missing data payload.");
                        errorMessageList.Add("Response missing data payload.");
                    }
                    else
                    {
                        var errorList = result.Data.Data.Where(item => item.Status == false).ToList();
                        foreach (var error in errorList)
                        {
                            foreach (var msg in error.Messages)
                            {
                                var ps = tapsiProduct.products.FirstOrDefault(p => p.id == error.Sku);
                                if (msg != null)
                                {
                                    var newPrice = ps != null ? ps.specialprice.ToString("#,##0") : "-";
                                    errorMessageList.Add(string.Format("{0,-20} | {1,-16} | {2,-16} | {3}", error.Sku, error.CurrentFinalPrice?.ToString("#,##0"), newPrice, new string(msg.ToString().ToCharArray().Reverse().ToArray())));
                                    _logger.Error("UpdateProduct => Sku: {Sku} | CurrentOriginalPrice: {OriginalPrice} | currentFinalPrice: {FinalPrice} | Error Msg: {Message}", error.Sku, error.CurrentOriginalPrice, error.CurrentFinalPrice, msg);
                                }
                            }
                        }

                        var successList = result.Data.Data.Where(item => item.Status == true).ToList();
                        foreach (var success in successList)
                        {
                            var ps = tapsiProduct.products.FirstOrDefault(p => p.id == success.Sku);
                            if (ps != null)
                            {
                                successMessageList.Add(string.Format("{0,-20} | {1,-16} | {2,-16} | {3}", success.Sku, success.CurrentFinalPrice?.ToString("#,##0"), ps.specialprice.ToString("#,##0"), ps.stock.ToString("#,##0")));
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
                    msg += ", Inner: " + ex.InnerException.Message;
                }
                _logger.Error("UpdateProduct => {Message}", msg);
                errorMessageList.Add(msg);
            }

            messageList.Add(ReturnType.Failure, errorMessageList);
            messageList.Add(ReturnType.Success, successMessageList);
            return messageList;
        }

        private async Task<HttpResponseMessage> SendProductUpdateAsync(TapsiProductViewModel tapsiProduct, string token)
        {
            var client = _httpClientFactory.CreateClient(nameof(Worker));
            var request = new HttpRequestMessage(HttpMethod.Put, "https://vendorgw.tapsi.shop/web/hub/vendors/v1/products");
            request.Headers.Add("accept", "application/json");
            request.Headers.Add("client-name", "Viravin.TapsiShop.Service");
            request.Headers.Add("client-version", "1.0.0.0");
            request.Headers.Add("TapsiShop.Hub.Authorization", token);

            var options = new JsonSerializerOptions
            {
                Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping
            };
            var payload = JsonSerializer.Serialize(tapsiProduct, options);
            request.Content = new StringContent(payload, Encoding.UTF8, "application/json");

            return await client.SendAsync(request);
        }

        private async Task<List<List<object>>?> GetGoogleSheetDataAsync()
        {
            List<List<object>>? lists = null;

            try
            {
                var range = $"{_settings.SheetName}{_settings.SheetColumnRange}";
                var request = _googleSheetValues.Get(_settings.GoogleSpreadSheetID, range);
                request.ValueRenderOption = SpreadsheetsResource.ValuesResource.GetRequest.ValueRenderOptionEnum.UNFORMATTEDVALUE;
                request.DateTimeRenderOption = SpreadsheetsResource.ValuesResource.GetRequest.DateTimeRenderOptionEnum.FORMATTEDSTRING;
                request.MajorDimension = SpreadsheetsResource.ValuesResource.GetRequest.MajorDimensionEnum.DIMENSIONUNSPECIFIED;
                var response = await request.ExecuteAsync();
                IList<IList<object>> values = response.Values;

                if (values != null && values.Count > 0)
                {
                    // Find the maximum number of columns
                    int maxColumns = values.Max(row => row.Count);

                    // Fill in missing cells
                    var filteredValues = values.Select(row =>
                    {
                        var filledRow = row.ToList();
                        while (filledRow.Count < maxColumns)
                        {
                            filledRow.Add(string.Empty);
                        }
                        return filledRow;
                    }).ToList();

                    lists = filteredValues.Where(q => !string.IsNullOrEmpty(q[_settings.TapsiShopHsinColumn].ToString().Trim())).ToList();

                }
            }
            catch (Exception ex)
            {
                lists = null;
                var msg = ex.Message;
                if (ex.InnerException != null && !string.IsNullOrEmpty(ex.InnerException.Message))
                {
                    msg += ", Inner: " + ex.InnerException.Message;
                }
                _logger.Error("GetGoogleSheetData: " + msg);
            }

            return lists;
        }

        private long GetDataAsync(string link, string color)
        {
            if (!link.IsNullOrEmpty())
            {
                List<ProductShopViewModel> productListForBox = _cache.Get<List<ProductShopViewModel>>(link);
                var product = productListForBox?.FirstOrDefault(q => q.IsInBox && q.Color.Equals(color) && q.Seller.Trim() == _settings.ViravinNameInSnappShop);
                if (product != null)
                {
                    _logger.Information($"GetDataAsync => Price: {product.Price} | Discount Percent: {product.PriceDiscountPercent}% | With Discount: {product.PriceWithDiscount} | Url: {link}");
                    if (product.PriceDiscountPercent > 0)
                    {
                        return product.PriceWithDiscount;
                    }

                    return product.Price;
                }
            }
            return 0;
        }

        private async Task<long> GetDataOldAsync(ChromeDriver driver, string url, string color)
        {
            try
            {
                SnappShopProvider shop = new SnappShopProvider();
                if (shop == null) return 0;

                //List<ProductShopViewModel> productList = await shop.GetDataAsync(driver, url);
                //var product = productList.FirstOrDefault(q => q.Seller == "ویراوین" && q.Color == color);

                //ProductShopViewModel? product = await shop.GetCustomizedDataAsync(driver, "https://snappshop.ir/product/snp-988520349", "ویراوین", "آبی تیره", "");
                ProductShopViewModel? product = await shop.GetCustomizedDataAsync(driver, url, _settings.TaskDelay, "ویراوین", color, "");
                //ProductShopViewModel? product = null;
                if (product != null)
                {
                    _logger.Information($"GetDataAsync => Price: {product.Price} | Discount Percent: {product.PriceDiscountPercent}% | With Discount: {product.PriceWithDiscount} | Url: {url}");
                    if (product.PriceDiscountPercent > 0)
                    {
                        return product.PriceWithDiscount;
                    }

                    return product.Price;
                }

                return 0;
            }
            catch (Exception ex)
            {
                var msg = ex.Message;
                if (ex.InnerException != null && !string.IsNullOrEmpty(ex.InnerException.Message))
                {
                    msg += ", Inner: " + ex.InnerException.Message;
                }
                _logger.Error("GetDataAsync: " + msg);
                return 0;
            }
        }

        public async Task SetCustomProductCountAsync(CommandLineArgs dataArg)
        {
            List<Dictionary<ReturnType, List<string>>> messageList = new List<Dictionary<ReturnType, List<string>>>();

            int updatedCount = 0;
            Console.WriteLine();
            Console.WriteLine("Performing update product count... ");
            Console.WriteLine();
            try
            {
                int index = 1;

                Console.BackgroundColor = ConsoleColor.Blue;
                Console.ForegroundColor = ConsoleColor.White;
                var progress = new ProgressBar();

                int totalTasks = 0;
                int currentTask = 1;
                while (true)
                {
                    var client = new HttpClient();
                    var request = new HttpRequestMessage(HttpMethod.Get, $"https://vendorgw.dartil.com/web/hub/vendors/v1/products/{index}/{_settings.TapsiShopGetMethodPageCount}");
                    request.Headers.Add("accept", "text/plain");
                    request.Headers.Add("client-name", "Swagger on HIT.Hastim.Hub.Endpoints.WebApi");
                    request.Headers.Add("client-version", "1.0.0.0");
                    request.Headers.Add("TapsiShop.Hub.Authorization", _settings.TapsiShopAuthorization);
                    //var content = new StringContent(string.Empty);
                    //content.Headers.ContentType = new MediaTypeHeaderValue("application/json");
                    var content = new StringContent(string.Empty, null, "application/json");
                    request.Content = content;
                    var response = await client.SendAsync(request);
                    //response.EnsureSuccessStatusCode();
                    if (response.StatusCode == System.Net.HttpStatusCode.BadRequest)
                    {
                        break;
                    }

                    var responseBody = await response.Content.ReadAsStringAsync();
                    var options = new JsonSerializerOptions
                    {
                        PropertyNameCaseInsensitive = true
                    };
                    TapsiGetProductViewModel data = JsonSerializer.Deserialize<TapsiGetProductViewModel>(responseBody, options);
                    if (data != null && data.Data != null && data.Success)
                    {
                        if (index == 1)
                        {
                            totalTasks = data.Data.TotalCount;
                        }
                        //int progressPercentage = ((_settings.TapsiShopGetMethodPageCount * index) * 100) / totalTasks;
                        //progress.Report((double)progressPercentage / 100);


                        //data.Data.Items.ForEach(item => item.AvailableQuantity = 2);
                        List<product> products = new List<product>();
                        foreach (var item in data.Data.Items)
                        {
                            if (Regex.IsMatch(item.Sku.Trim(), @"^[a-zA-Z0-9]+$"))
                            {
                                if (item.AvailableQuantity != dataArg.Count)
                                {
                                    product product = new product();
                                    product.id = item.Sku.Trim();
                                    product.stock = dataArg.Count;
                                    product.specialprice = long.Parse(item.FinalPrice.ToString().Replace(".00", ""));
                                    product.price = long.Parse(item.OriginalPrice.ToString().Replace(".00", ""));

                                    products.Add(product);
                                    updatedCount++;
                                }
                            }

                            int progressPercentage = (currentTask * 100) / totalTasks;
                            progress.Report((double)progressPercentage / 100);
                            currentTask++;
                            //await Task.Delay(100);
                        }

                        if (products.Count > 0)
                        {
                            TapsiProductViewModel tapsiProduct = new TapsiProductViewModel();
                            tapsiProduct.products = products;
                            var rtn = await UpdateProductAsync(tapsiProduct);
                            messageList.Add(rtn);
                            //errorList = errorList
                            //               .Concat(rtn)
                            //               .ToList();
                        }
                    }
                    index++;
                }
                Console.ResetColor();
                progress.Dispose();
                //Console.WriteLine("[########################################]  100%");
                Console.BackgroundColor = ConsoleColor.Black;
                Console.ForegroundColor = ConsoleColor.White;
                Console.ResetColor();
                Console.BackgroundColor = ConsoleColor.Blue;
                Console.ForegroundColor = ConsoleColor.White;
                Console.WriteLine("Done!");
                Console.ResetColor();
                Console.WriteLine();
                Console.Write("Checked ");
                Console.BackgroundColor = ConsoleColor.Yellow;
                Console.ForegroundColor = ConsoleColor.Black;
                Console.Write(" " + updatedCount.ToString() + " ");
                Console.ResetColor();
                Console.Write(" Product(s).");
                if (messageList.Count > 0)
                {
                    List<string> successList = new List<string>();
                    List<string> failureList = new List<string>();
                    foreach (var message in messageList)
                    {
                        foreach (KeyValuePair<ReturnType, List<string>> entry in message)
                        {
                            // do something with entry.Value or entry.Key
                            if (entry.Key.Equals(ReturnType.Success))
                            {
                                foreach (var item in entry.Value)
                                {
                                    successList.Add(item);
                                }
                            }
                            if (entry.Key.Equals(ReturnType.Failure))
                            {
                                foreach (var item in entry.Value)
                                {
                                    failureList.Add(item);
                                }
                            }
                        }
                    }
                    if (successList.Count > 0)
                    {
                        Console.WriteLine();
                        Console.WriteLine();
                        Console.ForegroundColor = ConsoleColor.Green;
                        Console.WriteLine($"Succes List ({successList.Count.ToString()}): ");
                        Console.BackgroundColor = ConsoleColor.Black;
                        Console.ForegroundColor = ConsoleColor.White;
                        Console.ResetColor();
                        Console.WriteLine();
                        Console.WriteLine(string.Format(" {0,-20}     | {1,-16} | {2,-16} | {3}", "            SKU ", "   Old Price ", "   New Price ", "   New Stock"));
                        Console.WriteLine();
                        foreach (var item in successList)
                        {
                            Console.ForegroundColor = ConsoleColor.Green;
                            Console.Write("  *  ");
                            Console.ResetColor();
                            Console.WriteLine(item);
                        }
                    }

                    if (failureList.Count > 0)
                    {
                        Console.WriteLine();
                        Console.WriteLine();
                        Console.ForegroundColor = ConsoleColor.Red;
                        Console.WriteLine($"Failure List ({failureList.Count.ToString()}): ");
                        Console.BackgroundColor = ConsoleColor.Black;
                        Console.ForegroundColor = ConsoleColor.White;
                        Console.ResetColor();
                        Console.WriteLine();
                        Console.WriteLine(string.Format(" {0,-20}     | {1,-16} | {2,-16} | {3}", "            SKU ", "   Old Price ", "   New Price ", "   Error Message"));
                        foreach (var item in failureList)
                        {
                            Console.ForegroundColor = ConsoleColor.Red;
                            Console.Write("  *  ");
                            Console.ResetColor();
                            Console.WriteLine(item);
                        }
                    }
                }

                await ReturnMenuQuit();
            }
            catch (Exception ex)
            {
                var msg = ex.Message;
                if (ex.InnerException != null && !string.IsNullOrEmpty(ex.InnerException.Message))
                {
                    msg += ", Inner: " + ex.InnerException.Message;
                }
                _logger.Error("SetCustomProductCountAsync: " + msg);
            }
        }

        protected async Task ReturnMenuQuit()
        {
            bool first = true;
            ConsoleKey input;
            do
            {
                if (first)
                {
                    first = false;
                    Console.WriteLine();
                    Console.WriteLine();
                    Console.Write("Press 'M' to return the Main Menu or 'Q' to Quit the App?  (M/Q)");
                }
                input = Console.ReadKey(true).Key;
            } while (input != ConsoleKey.M && input != ConsoleKey.Q);

            switch (input)
            {
                case ConsoleKey.M:
                    await Program.Main(Array.Empty<string>());
                    break;
                case ConsoleKey.Q:
                    Environment.Exit(0);
                    return;
            }
        }

        #region Use Cache
        private async Task<bool> FillingCacheAsync(List<List<object>> filteredValues)
        {
            DateTime StartDate = DateTime.Now;
            DateTime EndDate = DateTime.Now;
            var taskDuration = EndDate - StartDate;
            bool result = false;

            try
            {
                ShopCreator? shopCreator = new SnappShopCreator()
                {
                    IsActive = true,
                    Options = new CrawlerOptions
                    {
                        Delay = _settings.TaskDelay,
                        Method = CrawlerMethod.Api,
                        RepeatCount = 5,
                        ShowChrome = _settings.ShowChrome
                    }
                };
                if (shopCreator != null)
                {
                    var columnLinkIndex = _settings.SnappshopLinkColumn;
                    List<object> links = filteredValues.Select(row => row[columnLinkIndex]).Distinct().ToList();
                    if (links.Count > 0)
                    {
                        result = await ShopFillCacheAsync(shopCreator, links);  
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

                Console.WriteLine(msg);

                result = false;

                EndDate = DateTime.Now;
                taskDuration = EndDate - StartDate;
            }

            EndDate = DateTime.Now;
            taskDuration = EndDate - StartDate;

            _cache.SaveCacheToFile();

            return result;
        }

        private async Task<bool> ShopFillCacheAsync(ShopCreator shopCreator, List<object> links)
        {
            bool result = false;
            try
            {
                int index = 0;
                int totalTasks = links.Count;
                int batchSize = _settings.BatchSizeForRunTasks;
                DateTime StartDate = DateTime.Now;
                var shopName = ReverseStringWithNumbers(shopCreator.Name);
                var lastValues = links.Where(q => q != null && !string.IsNullOrEmpty(q.ToString().Replace("-", "").Replace("_", "").Trim())).ToList();
                for (int i = 0; i < lastValues.Count; i += batchSize)
                {
                    var tasks = new List<Task>();
                    var linkBatchList = lastValues.Skip(i).Take(batchSize).ToList();
                    foreach (var link in linkBatchList)
                    {
                        var url = link.ToString().Trim().UrlCorrection();
                        tasks.Add(Task.Run(() => GetAllShopDataAsync(shopCreator, url)));
                    }
                    await Task.WhenAll(tasks);
                    //progress.Report((double)((index * 100) / totalTasks) / 100);
                    index += linkBatchList.Count();
                }
                DateTime EndDate = DateTime.Now;
                var taskDuration = EndDate - StartDate;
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

        private async Task GetAllShopDataAsync(ShopCreator shopCreator, string link)
        {
            // لینک در مرحله قبل (ShopFillCacheAsync) اصلاح شده،
            // اینجا فقط اگر در کش نبود می‌رویم از شاپ می‌خوانیم و کش می‌کنیم.
            if (_cache.Get<List<ProductShopViewModel>>(link) == null)
            {
                List<ProductShopViewModel> productList = await shopCreator.GetDataAsync(link);
                _cache.Set<List<ProductShopViewModel>>(link, productList, DateTimeOffset.Now.AddHours(2));
            }
        }

        #endregion
    }
}
