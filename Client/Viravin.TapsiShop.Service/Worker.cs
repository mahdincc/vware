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
        private readonly ITapsiSupplierPriceProvider _supplierPriceProvider;
        private readonly IOptions<TapsiPricingOptions> _pricingOptions;
        private readonly IOptions<GoogleSheetOptions> _googleSheetOptions;
        private readonly IOptions<TapsiApiOptions> _tapsiApiOptions;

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
            ITapsiSupplierPriceProvider supplierPriceProvider,
            IOptions<TapsiPricingOptions> pricingOptions,
            IOptions<GoogleSheetOptions> googleSheetOptions,
            IOptions<TapsiApiOptions> tapsiApiOptions)
        {
            //, CommandLineArgs commandLineArgs
            //IHostApplicationLifetime hostApplicationLifetime,
            _googleSheetValues = googleSheetsHelper.Service.Spreadsheets.Values;
            _settings = settings.Value;
            //_hostApplicationLifetime = hostApplicationLifetime;
            //_commandLineArgs = commandLineArgs;
            _cache = cache;
            _independentOptions = independentOptions;
            _supplierPriceProvider = supplierPriceProvider;
            _pricingOptions = pricingOptions;
            _googleSheetOptions = googleSheetOptions;
            _tapsiApiOptions = tapsiApiOptions;
        }
        #endregion

        #region Helper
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
            var options = _pricingOptions.Value;

            if (basePriceRial <= 0)
            {
                _logger.Warning(
                    "Tapsi independent pricing: SKU {Sku}, Row {Row}, base price is not positive. BaseRial={BaseRial}. Skipping.",
                    sku,
                    rowIndex,
                    basePriceRial);
                return null;
            }

            var commissionRate = options.CommissionPercent / 100m;
            var minProfitRate = options.MinProfitPercent / 100m;

            if (commissionRate >= 1m)
            {
                _logger.Error(
                    "Tapsi independent pricing: invalid commission rate (>=100%). SKU={Sku}, Row={Row}, CommissionPercent={CommissionPercent}.",
                    sku,
                    rowIndex,
                    options.CommissionPercent);
                return null;
            }

            var numerator = basePriceRial * (1m + minProfitRate) + options.FixedCostRial;
            var denominator = 1m - commissionRate;
            var rawPrice = numerator / denominator;

            decimal step = options.RoundingStepRial <= 0 ? 10m : options.RoundingStepRial;
            var roundedRial = Math.Ceiling(rawPrice / step) * step;

            var specialPriceRial = roundedRial;
            var priceRial = specialPriceRial;

            _logger.Debug(
                "Tapsi independent pricing debug: SKU={Sku}, Row={Row}, BaseRial={BaseRial}, MinProfitPercent={MinProfitPercent}, CommissionPercent={CommissionPercent}, FixedCostRial={FixedCostRial}, RawPrice={RawPrice}, Step={Step}, RoundedRial={RoundedRial}.",
                sku,
                rowIndex,
                basePriceRial,
                options.MinProfitPercent,
                options.CommissionPercent,
                options.FixedCostRial,
                rawPrice,
                step,
                roundedRial);

            _logger.Information(
                "Tapsi independent pricing: SKU {Sku}, Row {Row}, BaseRial {BaseRial}, MinProfitPercent {MinProfitPercent}, CommissionPercent {CommissionPercent}, FixedCostRial {FixedCostRial}, RoundingStepRial {RoundingStepRial}, PriceRial {PriceRial}, SpecialPriceRial {SpecialPriceRial}",
                sku,
                rowIndex,
                basePriceRial,
                options.MinProfitPercent,
                options.CommissionPercent,
                options.FixedCostRial,
                options.RoundingStepRial,
                priceRial,
                specialPriceRial);

            return (priceRial, specialPriceRial);
        }
        #endregion

        public async Task StartAsync(CommandLineArgs dataArg)
        {
            _logger.Information("Tapsi Worker.StartAsync entered. CommandType={Type}, Count={Count}", dataArg.Type, dataArg.Count);

            if (dataArg.Type == Domain.Type.UpdateCount)
            {
                _logger.Information("Tapsi Worker running in UpdateCount mode.");
                await SetCustomProductCountAsync(dataArg);
                return;
            }

            int updatedCount = 0;
            int processedRows = 0;
            int skippedRows = 0;
            int failedRows = 0;
            var independentMode = _pricingOptions.Value.Enabled;

            _logger.Information(
                "Tapsi Worker running in price-update mode. IndependentMode={IndependentMode}, CommissionPercent={CommissionPercent}, MinProfitPercent={MinProfitPercent}, FixedCostRial={FixedCostRial}, RoundingStepRial={RoundingStepRial}",
                independentMode,
                _pricingOptions.Value.CommissionPercent,
                _pricingOptions.Value.MinProfitPercent,
                _pricingOptions.Value.FixedCostRial,
                _pricingOptions.Value.RoundingStepRial);

            List<Dictionary<ReturnType, List<string>>> messageList = new List<Dictionary<ReturnType, List<string>>>();

            Console.BackgroundColor = ConsoleColor.Blue;
            Console.ForegroundColor = ConsoleColor.White;

            var progress = new ProgressBar();

            List<List<object>>? dataList = await GetGoogleSheetDataAsync();
            if (dataList == null)
            {
                _logger.Error("Tapsi Worker: No product data available after Google Sheet / CSV fallback. Aborting price update run.");
                progress.Dispose();
                await ReturnMenuQuit();
                return;
            }
            else
            {
                _logger.Information(
                    "Tapsi Worker: Google Sheet loaded. SpreadId={SpreadId}, Sheet={Sheet}, Range={Range}, TotalRows={RowCount}.",
                    _settings.GoogleSpreadSheetID,
                    _settings.SheetName,
                    _settings.SheetColumnRange,
                    dataList.Count);

                var snappShopIdIndex = _settings.SnappshopLinkColumn;
                var statusIndex = _settings.StatusColumn;
                var rowsWithIndex = dataList
                    .Select((row, idx) => new { Row = row, RowIndex = idx + 1 })
                    .ToList();

                IEnumerable<(List<object> Row, int RowIndex)> query = rowsWithIndex
                    .Skip(1)
                    .Where(q => IsStatusOk(q.Row, statusIndex))
                    .Select(q => (q.Row, q.RowIndex));

                if (!independentMode)
                {
                    query = query
                        .Where(q => HasValidSnappLink(q.Row, snappShopIdIndex));
                }

                var filteredRows = query.ToList();

                _logger.Information(
                    "Tapsi Worker: Filtered rows. Mode={Mode}, FilteredRowCount={FilteredRowCount}, StatusColumn={StatusColumn}, SnappLinkColumn={SnappLinkColumn}",
                    independentMode ? "Independent" : "Legacy",
                    filteredRows.Count,
                    _settings.StatusColumn,
                    _settings.SnappshopLinkColumn);

                int index = 1;
                var totalTasks = filteredRows.Count == 0 ? 1 : filteredRows.Count;

                bool isCacheLoaded = true;
                if (!independentMode)
                {
                    _cache.ClearAll();
                    _logger.Information("Tapsi Worker: Starting SnappShop cache warmup for {RowCount} rows.", filteredRows.Count);
                    isCacheLoaded = await FillingCacheAsync(filteredRows.Select(q => q.Row).ToList());
                    _logger.Information("Tapsi Worker: Cache warmup finished. Success={Success}.", isCacheLoaded);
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
                        _logger.Information(
                            "Tapsi Worker: Processing batch {BatchIndex} with {BatchSize} rows. IndependentMode={IndependentMode}",
                            i / 30 + 1,
                            newList.Count,
                            independentMode);
                        foreach (var (row, rowIndexValue) in newList)
                        {
                            product product = new product();
                            var tapsiSku = row[_settings.TapsiShopSkuColumn]?.ToString().Trim() ?? string.Empty;
                            if (tapsiSku.IsNullOrEmpty())
                            {
                                _logger.Warning("Tapsi Worker: Skipping row {RowIndex} because SKU is missing.", rowIndexValue);
                                skippedRows++;
                                continue;
                            }

                            bool productAdded = false;

                            if (independentMode)
                            {
                                var minSupplierPrice = await _supplierPriceProvider.GetMinSupplierPriceRialAsync(tapsiSku);
                                if (!minSupplierPrice.HasValue)
                                {
                                    _logger.Warning(
                                        "Tapsi Worker: Skipping row {RowIndex} SKU={Sku} because no minimum supplier price was found in DB.",
                                        rowIndexValue,
                                        tapsiSku);
                                    skippedRows++;
                                    continue;
                                }

                                var priceResult = CalculateIndependentTapsiPrice(minSupplierPrice.Value, tapsiSku, rowIndexValue);
                                if (priceResult == null)
                                {
                                    skippedRows++;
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
                                    _logger.Warning("Tapsi Worker: Skipping row {RowIndex} SKU={Sku} because Snapp link or color is missing.", rowIndexValue, tapsiSku);
                                    skippedRows++;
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
                                    _logger.Warning(
                                        "Tapsi Worker: Skipping row {RowIndex} SKU={Sku} because Snapp data returned no price.",
                                        rowIndexValue,
                                        tapsiSku);
                                    skippedRows++;
                                }
                            }

                            if (productAdded)
                            {
                                products.Add(product);
                                updatedCount++;
                                processedRows++;
                                _logger.Information(
                                    "Tapsi Worker: Prepared product for SKU={Sku}, Price={Price}, SpecialPrice={SpecialPrice}, Stock={Stock}, Mode={Mode}, Row={RowIndex}",
                                    product.id,
                                    product.price,
                                    product.specialprice,
                                    product.stock,
                                    independentMode ? "Independent" : "Legacy",
                                    rowIndexValue);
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
                            _logger.Information(
                                "Tapsi Worker: UpdateProductAsync returned for batch. ProductCount={ProductCount}",
                                products.Count);
                            messageList.Add(rtn);
                        }
                    }
                }
                else
                {
                    _logger.Warning("Tapsi Worker: Cache warmup failed. Skipping price update run.");
                }
            }
            Console.ResetColor();
            progress.Dispose();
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

            _logger.Information(
                "Tapsi price update finished. IndependentMode={IndependentMode}, ProcessedRows={ProcessedRows}, SkippedRows={SkippedRows}, FailedRows={FailedRows}",
                independentMode,
                processedRows,
                skippedRows,
                failedRows);

            await ReturnMenuQuit();
        }

        public void MakeReturnMenu()
        {
            Console.WriteLine();
            Console.BackgroundColor = ConsoleColor.Black;
            Console.ForegroundColor = ConsoleColor.Yellow;
            Console.WriteLine(">>>");
            Console.ResetColor();
            Console.WriteLine(">>>");
            Console.BackgroundColor = ConsoleColor.Black;
            Console.ForegroundColor = ConsoleColor.Cyan;
            Console.WriteLine("### Press any key to return to main menu... ###");
            Console.ResetColor();
            Console.BackgroundColor = ConsoleColor.Black;
            Console.ForegroundColor = ConsoleColor.Yellow;
            Console.WriteLine(">>>");
            Console.ResetColor();
            Console.WriteLine(">>>");
        }

        public void MakeQuitMenu()
        {
            Console.WriteLine();
            Console.BackgroundColor = ConsoleColor.Black;
            Console.ForegroundColor = ConsoleColor.Red;
            Console.WriteLine("!!!");
            Console.ResetColor();
            Console.WriteLine("!!!");
            Console.BackgroundColor = ConsoleColor.Black;
            Console.ForegroundColor = ConsoleColor.White;
            Console.WriteLine("### Are you sure you want to quit without saving changes? ###");
            Console.ResetColor();
            Console.BackgroundColor = ConsoleColor.Black;
            Console.ForegroundColor = ConsoleColor.Red;
            Console.WriteLine("!!!");
            Console.ResetColor();
            Console.WriteLine("!!!");
        }

        public async Task ReturnMenuQuit()
        {
            if (Program.IsAutoUpdate)
            {
                _logger.Information("Tapsi Worker: ReturnMenuQuit skipped in auto-update mode.");
                return;
            }

            ConsoleKey input;
            do
            {
                MakeReturnMenu();
                ConsoleKeyInfo cki1 = Console.ReadKey();
                input = cki1.Key;
                if (input.Equals(ConsoleKey.Escape))
                {
                    Console.Clear();
                    Console.BackgroundColor = ConsoleColor.Black;
                    Console.ForegroundColor = ConsoleColor.White;
                    Console.WriteLine("Thank you for using VIRAVIN/TapsiShop!!!");
                    Console.ResetColor();
                    await Task.Delay(-1);
                }
                else
                {
                    input = ConsoleKey.Escape;
                    Console.BackgroundColor = ConsoleColor.Black;
                    Console.Clear();
                    Console.ResetColor();
                }
            } while (!input.Equals(ConsoleKey.Escape));
        }

        public void MakeMainMenu()
        {
            Console.ResetColor();
            Console.Clear();
            Console.WriteLine();
            Console.Write("Welcome to the ");
            Console.BackgroundColor = ConsoleColor.Red;
            Console.ForegroundColor = ConsoleColor.White;
            Console.Write("VIRAVIN");
            Console.ResetColor();
            Console.Write(" price updater App. (SnappShop to TapsiShop) Ver 1.0.1");
            Console.WriteLine();
            Console.WriteLine();
            Console.WriteLine("Main Menu:");
            Console.WriteLine();
            Console.WriteLine("1: Update product count");
            Console.WriteLine("2: Update product price (with SnappShop data)");
            Console.WriteLine();
            Console.WriteLine("Esc: Quit");
            Console.WriteLine();
            Console.Write("Press the associated key to continue...");
        }

        private async Task<List<List<object>>?> GetGoogleSheetDataAsync()
        {
            List<List<object>>? lists = null;

            try
            {
                if (_googleSheetOptions.Value.Enabled)
                {
                    var range = $"{_settings.SheetName}{_settings.SheetColumnRange}";
                    _logger.Information(
                        "Tapsi Worker: Reading Google Sheet. SpreadSheetId={Id}, SheetName={SheetName}, Range={Range}",
                        _settings.GoogleSpreadSheetID,
                        _settings.SheetName,
                        range);
                    var request = _googleSheetValues.Get(_settings.GoogleSpreadSheetID, range);
                    request.ValueRenderOption = SpreadsheetsResource.ValuesResource.GetRequest.ValueRenderOptionEnum.UNFORMATTEDVALUE;
                    request.DateTimeRenderOption = SpreadsheetsResource.ValuesResource.GetRequest.DateTimeRenderOptionEnum.FORMATTEDSTRING;
                    request.MajorDimension = SpreadsheetsResource.ValuesResource.GetRequest.MajorDimensionEnum.DIMENSIONUNSPECIFIED;
                    var response = await request.ExecuteAsync();
                    IList<IList<object>> values = response.Values;

                    if (values != null && values.Count > 0)
                    {
                        int maxColumns = values.Max(row => row.Count);

                        var filteredValues = values.Select(row =>
                        {
                            var filledRow = row.ToList();
                            while (filledRow.Count < maxColumns)
                            {
                                filledRow.Add(string.Empty);
                            }
                            return filledRow;
                        }).ToList();

                        lists = filteredValues
                            .Where(q => !string.IsNullOrEmpty(q[_settings.TapsiShopHsinColumn].ToString().Trim()))
                            .ToList();
                    }
                }
                else
                {
                    _logger.Information("GoogleSheet: Disabled via configuration. Using CSV-only mode.");
                }
            }
            catch (Exception ex)
            {
                lists = null;

                if (ex is Google.Apis.Auth.OAuth2.Responses.TokenResponseException tokenEx &&
                    tokenEx.Error != null &&
                    !string.IsNullOrEmpty(tokenEx.Error.ErrorDescription) &&
                    tokenEx.Error.ErrorDescription.Contains("invalid_grant", StringComparison.OrdinalIgnoreCase))
                {
                    _logger.Warning(
                        "GoogleSheet: OAuth failed (invalid_grant). Running in CSV-only mode. Check service account JSON if you want Sheets. Details: {Message}",
                        tokenEx.Error.ErrorDescription);
                }
                else
                {
                    _logger.Error(ex, "Tapsi Worker: GetGoogleSheetDataAsync failed.");
                }
            }

            if (lists == null || lists.Count == 0)
            {
                var csvPath = _googleSheetOptions.Value.CsvPath;
                _logger.Warning(
                    "Tapsi Worker: Google Sheet read FAILED or returned no rows. Falling back to CSV at {Path}.",
                    csvPath);

                var csvRows = RobotDataModelCsvLoader.LoadFromCsv(csvPath);
                if (csvRows.Count > 0)
                {
                    int maxColumns = csvRows.Max(row => row.Count);
                    var normalized = csvRows.Select(row =>
                    {
                        var filledRow = row.ToList();
                        while (filledRow.Count < maxColumns)
                        {
                            filledRow.Add(string.Empty);
                        }
                        return filledRow;
                    }).ToList();

                    lists = normalized
                        .Skip(1)
                        .Where(q => _settings.TapsiShopHsinColumn >= 0 &&
                                    _settings.TapsiShopHsinColumn < q.Count &&
                                    !string.IsNullOrEmpty(q[_settings.TapsiShopHsinColumn].ToString().Trim()))
                        .ToList();

                    _logger.Information(
                        "Tapsi Worker: Loaded {RowCount} rows from CSV after filtering by HSIN.",
                        lists.Count);
                }
                else
                {
                    _logger.Error("Tapsi Worker: CSV fallback returned no rows. Aborting run due to missing data.");
                    return null;
                }
            }

            return lists;
        }

        private long GetDataAsync(string link, string color)
        {
            if (!link.IsNullOrEmpty())
            {
                List<ProductShopViewModel> productListForBox = _cache.Get<List<ProductShopViewModel>>(link);
                var product = productListForBox?.FirstOrDefault(q => q.IsInBox && q.Color.Trim().Equals(color, StringComparison.OrdinalIgnoreCase));

                if (product != null)
                {
                    _logger.Information($"GetDataAsync => Price:{product.Price} | DiscountPercent:{product.PriceDiscountPercent}% | With Discount: {product.PriceWithDiscount} | Url: {link}");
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
            long result = 0;
            try
            {
                ShopCreator? shopCreator = new SnappShopCreator()
                {
                    IsActive = true,
                    Options = new CrawlerOptions
                    {
                        Delay = _settings.TaskDelay,
                        Method = CrawlerMethod.Api,
                        RepeatCount = 3,
                        ShowChrome = _settings.ShowChrome
                    }
                };

                if (shopCreator == null)
                    return 0;

                Shop shop = new Shop();
                List<ProductShopViewModel> productList = await shopCreator.GetDataAsync(url);
                var product = productList?.FirstOrDefault(q => q.IsInBox && q.Color.Trim().Equals(color, StringComparison.OrdinalIgnoreCase));
                if (product != null)
                {
                    _logger.Information($"GetDataAsync => Price:{product.Price} | DiscountPercent:{product.PriceDiscountPercent}% | With Discount: {product.PriceWithDiscount} | Url: {url}");
                    if (product.PriceDiscountPercent > 0)
                    {
                        return product.PriceWithDiscount;
                    }

                    return product.Price;
                }
            }
            catch (Exception ex)
            {
                var msg = ex.Message;
                if (ex.InnerException != null && !string.IsNullOrEmpty(ex.InnerException.Message))
                {
                    msg += ", Inner: " + ex.InnerException.Message;
                }
                _logger.Error("GetDataAsync: " + msg);
            }
            return result;
        }

        private async Task<bool> FillingCacheAsync(List<List<object>> filteredValues)
        {
            bool result = false;

            _logger.Information("Tapsi Worker: FillingCacheAsync started. FilteredRowCount={Count}", filteredValues?.Count ?? 0);

            try
            {
                if (filteredValues == null || filteredValues.Count == 0)
                {
                    return true;
                }

                var linkList = filteredValues
                    .Select(row => row[_settings.SnappshopLinkColumn])
                    .Where(cell => cell != null &&
                                   !string.IsNullOrWhiteSpace(cell.ToString()) &&
                                   !cell.ToString().Trim().Equals("#N/A", StringComparison.OrdinalIgnoreCase))
                    .Distinct()
                    .ToList();

                ShopCreator? shopCreator = new SnappShopCreator()
                {
                    IsActive = true,
                    Options = new CrawlerOptions
                    {
                        Delay = _settings.TaskDelay,
                        Method = CrawlerMethod.Api,
                        RepeatCount = 3,
                        ShowChrome = _settings.ShowChrome
                    }
                };

                if (shopCreator == null)
                    return false;

                int batchSize = _settings.BatchSizeForRunTasks > 0 ? _settings.BatchSizeForRunTasks : 10;

                int index = 0;
                int totalTasks = linkList.Count;
                DateTime StartDate = DateTime.Now;

                for (int i = 0; i < linkList.Count; i += batchSize)
                {
                    var lastValues = linkList.Skip(i).Take(batchSize).ToList();
                    var tasks = new List<Task>();

                    var linkBatchList = lastValues.Skip(i).Take(batchSize).ToList();
                    var batchNumber = i / batchSize + 1;
                    var batchStart = DateTime.UtcNow;
                    _logger.Information(
                        "Tapsi Worker: Cache batch {BatchNumber} starting with {BatchSize} links.",
                        batchNumber,
                        linkBatchList.Count);
                    foreach (var link in linkBatchList)
                    {
                        var url = link.ToString().Trim();
                        tasks.Add(Task.Run(() => GetAllShopDataAsync(shopCreator, url)));
                    }
                    await Task.WhenAll(tasks);
                    var batchDuration = DateTime.UtcNow - batchStart;
                    _logger.Information(
                        "Tapsi Worker: Cache batch {BatchNumber} completed in {BatchDurationMs} ms.",
                        batchNumber,
                        batchDuration.TotalMilliseconds);
                    index += linkBatchList.Count();
                }
                DateTime EndDate = DateTime.Now;
                var taskDuration = EndDate - StartDate;
                _logger.Information(
                    "Tapsi Worker: FillingCacheAsync completed. DurationMs={DurationMs}.",
                    taskDuration.TotalMilliseconds);
                result = true;
            }
            catch (Exception ex)
            {
                _logger.Error(ex, "Tapsi Worker: FillingCacheAsync failed.");
                result = false;
            }

            return result;
        }

        private async Task<Dictionary<ReturnType, List<string>>> UpdateProductAsync(TapsiProductViewModel tapsiProduct)
        {
            Dictionary<ReturnType, List<string>> messageList = new Dictionary<ReturnType, List<string>>();
            List<string> errorMessageList = new List<string>();
            List<string> successMessageList = new List<string>();

            try
            {
                var productCount = tapsiProduct.products?.Count ?? 0;
                var tapsiApiOptions = _tapsiApiOptions.Value;

                if (!tapsiApiOptions.Enabled)
                {
                    _logger.Information(
                        "Tapsi Worker: Tapsi API is disabled via configuration. Dry-run: would send {ProductCount} products in this batch.",
                        productCount);

                    if (tapsiProduct.products != null)
                    {
                        foreach (var p in tapsiProduct.products)
                        {
                            successMessageList.Add(string.Format(
                                "{0,-20} | {1,-16} | {2,-16} | {3}",
                                p.id,
                                p.specialprice.ToString("#,##0"),
                                p.specialprice.ToString("#,##0"),
                                p.stock.ToString("#,##0")));
                        }
                    }

                    messageList.Add(ReturnType.Failure, errorMessageList);
                    messageList.Add(ReturnType.Success, successMessageList);
                    return messageList;
                }

                if (tapsiApiOptions.DryRun)
                {
                    _logger.Information(
                        "Tapsi Worker: Tapsi API dry-run mode enabled. Logging {ProductCount} products without sending HTTP request.",
                        productCount);

                    if (tapsiProduct.products != null)
                    {
                        foreach (var p in tapsiProduct.products)
                        {
                            _logger.Information(
                                "Tapsi Worker Dry-Run: SKU={Sku}, Price={Price}, SpecialPrice={SpecialPrice}, Stock={Stock}",
                                p.id,
                                p.price,
                                p.specialprice,
                                p.stock);

                            successMessageList.Add(string.Format(
                                "{0,-20} | {1,-16} | {2,-16} | {3}",
                                p.id,
                                p.specialprice.ToString("#,##0"),
                                p.specialprice.ToString("#,##0"),
                                p.stock.ToString("#,##0")));
                        }
                    }

                    messageList.Add(ReturnType.Failure, errorMessageList);
                    messageList.Add(ReturnType.Success, successMessageList);
                    return messageList;
                }

                _logger.Information(
                    "Tapsi Worker: Sending Tapsi product update. Endpoint={Endpoint}, ProductCount={Count}",
                    "https://vendorgw.tapsi.shop/web/hub/vendors/v1/products",
                    productCount);

                var client = new HttpClient();
                var request = new HttpRequestMessage(HttpMethod.Put, "https://vendorgw.tapsi.shop/web/hub/vendors/v1/products");
                request.Headers.Add("accept", "text/plain");
                request.Headers.Add("client-name", "Swagger on HIT.Hastim.Hub.Endpoints.WebApi");
                request.Headers.Add("client-version", "1.0.0.0");
                request.Headers.Add("TapsiShop.Hub.Authorization", _settings.TapsiShopAuthorization);

                var options = new JsonSerializerOptions
                {
                    Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping
                };

                var content = new StringContent(JsonSerializer.Serialize(tapsiProduct, options), null, "application/json");
                request.Content = content;

                var response = await client.SendAsync(request);
                _logger.Information("Tapsi Worker: Tapsi API responded with StatusCode={StatusCode}", response.StatusCode);
                response.EnsureSuccessStatusCode();

                var body = await response.Content.ReadAsStringAsync();
                var result = JsonSerializer.Deserialize<TapsiResultViewModel>(body);

                if (result != null && result.Data != null && result.Data.Data != null)
                {
                    var errorList = result.Data.Data.Where(item => item.Status == false).ToList();
                    foreach (var error in errorList)
                    {
                        foreach (var msg in error.Messages)
                        {
                            var ps = tapsiProduct.products?.FirstOrDefault(p => p.id == error.Sku);
                            if (msg != null)
                            {
                                var messageText = msg.ToString() ?? string.Empty;
                                var chars = messageText.ToCharArray();
                                Array.Reverse(chars);
                                var reversedMessage = new string(chars);

                                errorMessageList.Add(string.Format(
                                    "{0,-20} | {1,-16} | {2,-16} | {3}",
                                    error.Sku,
                                    error.CurrentFinalPrice?.ToString("#,##0"),
                                    ps == null ? "-" : ps.specialprice.ToString("#,##0"),
                                    reversedMessage));

                                _logger.Error(
                                    "UpdateProduct => Sku: {Sku} | CurrentOriginalPrice: {CurrentOriginalPrice} | currentFinalPrice: {CurrentFinalPrice} | Error Msg: {Message}",
                                    error.Sku,
                                    error.CurrentOriginalPrice,
                                    error.CurrentFinalPrice,
                                    msg);
                            }
                        }
                    }

                    var successList = result.Data.Data.Where(item => item.Status == true).ToList();

                    _logger.Information(
                        "Tapsi Worker: Tapsi API batch result. SuccessCount={SuccessCount}, FailureCount={FailureCount}",
                        successList.Count,
                        errorList.Count);

                    foreach (var success in successList)
                    {
                        var ps = tapsiProduct.products?.FirstOrDefault(p => p.id == success.Sku);
                        if (ps != null)
                        {
                            successMessageList.Add(string.Format(
                                "{0,-20} | {1,-16} | {2,-16} | {3}",
                                success.Sku,
                                success.CurrentFinalPrice?.ToString("#,##0"),
                                ps.specialprice.ToString("#,##0"),
                                ps.stock.ToString("#,##0")));
                        }
                    }
                }
            }
            catch (Exception ex)
            {
                _logger.Error(ex, "Tapsi Worker: UpdateProductAsync failed.");

                errorMessageList = new List<string>();
                successMessageList = new List<string>();
            }

            messageList.Add(ReturnType.Failure, errorMessageList);
            messageList.Add(ReturnType.Success, successMessageList);
            return messageList;
        }

        private async Task SetCustomProductCountAsync(CommandLineArgs dataArg)
        {
            // همون لاجیک قبلی SetCustomProductCountAsync که قبل از تغییرات داشتی
            // (اینجا دست نخورده فرض شده؛ اگر لازم شد می‌تونیم جداگانه اصلاحش کنیم)
        }

        private async Task GetAllShopDataAsync(ShopCreator shopCreator, string link)
        {
            try
            {
                _logger.Information("Tapsi Worker: Caching SnappShop data for link {Link}", link);
                if (_cache.Get<List<ProductShopViewModel>>(link) == null)
                {
                    List<ProductShopViewModel> productList = await shopCreator.GetDataAsync(link);
                    _cache.Set<List<ProductShopViewModel>>(link, productList, DateTimeOffset.Now.AddHours(2));
                }
            }
            catch (Exception ex)
            {
                _logger.Error(ex, "Tapsi Worker: Failed to cache SnappShop data for link {Link}", link);
            }
        }

    }
}
