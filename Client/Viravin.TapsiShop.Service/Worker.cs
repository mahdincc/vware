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
using Serilog.Context;
using System.Globalization;
using System.Linq;
using System.Net;
using System.Text.Json;
using System.Text.RegularExpressions;
using Viravin.TapsiShop.Service.Cache;
using Viravin.TapsiShop.Service.Core;
using Viravin.TapsiShop.Service.Core.Locking;
using Viravin.TapsiShop.Service.Core.Models;
using Viravin.TapsiShop.Service.Core.Qa;
using Viravin.TapsiShop.Service.Domain;
using Viravin.TapsiShop.Service.Helper;
using Viravin.TapsiShop.Service.Options;
using ILogger = Serilog.ILogger;

namespace Viravin.TapsiShop.Service
{
    public class Worker //: BackgroundService
    {
        // VERIFICATION
        // Build: dotnet build Client/Viravin.TapsiShop.Service -c Debug
        // Run: dotnet run --project Client/Viravin.TapsiShop.Service -- --tapsi-auto-update
        // Manual scenario: change stock in Tapsi via UI or API, run worker and observe that snapshot mismatch triggers update batch containing the SKU.

        #region Fields and Variables
        //private readonly IHostApplicationLifetime _hostApplicationLifetime;
        private readonly SettingsViewModel _settings;
        private static readonly ILogger _logger = Log.ForContext<Worker>();
        private SpreadsheetsResource.ValuesResource _googleSheetValues;
        //private readonly CommandLineArgs _commandLineArgs;
        private readonly CacheService _cache;
        private readonly ITapsiPricingEngine _pricingEngine;
        private readonly ITapsiPricingInputMapper _pricingInputMapper;
        private readonly IOptions<TapsiPricingOptions> _pricingOptions;
        private readonly IOptions<GoogleSheetOptions> _googleSheetOptions;
        private readonly IOptions<TapsiApiOptions> _tapsiApiOptions;
        private readonly ClearTapsiStock _clearTapsiStock;
        private readonly ITapsiCatalogReader _catalogReader;
        private readonly Services.Interfaces.ITapsiShopApiClient _tapsiApiClient;
        private readonly ITapsiQaSink _qaSink;
        private readonly IRunLock _runLock;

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
            ITapsiPricingEngine pricingEngine,
            ITapsiPricingInputMapper pricingInputMapper,
            IOptions<TapsiPricingOptions> pricingOptions,
            IOptions<GoogleSheetOptions> googleSheetOptions,
            ClearTapsiStock clearTapsiStock,
            ITapsiCatalogReader catalogReader,
            IOptions<TapsiApiOptions> tapsiApiOptions,
            Services.Interfaces.ITapsiShopApiClient tapsiApiClient,
            ITapsiQaSink qaSink,
            IRunLock runLock)
        {
            //, CommandLineArgs commandLineArgs
            //IHostApplicationLifetime hostApplicationLifetime,
            _googleSheetValues = googleSheetsHelper.Service.Spreadsheets.Values;
            _settings = settings.Value;
            //_hostApplicationLifetime = hostApplicationLifetime;
            //_commandLineArgs = commandLineArgs;
            _cache = cache;
            _pricingEngine = pricingEngine;
            _pricingInputMapper = pricingInputMapper;
            _pricingOptions = pricingOptions;
            _googleSheetOptions = googleSheetOptions;
            _clearTapsiStock = clearTapsiStock;
            _tapsiApiOptions = tapsiApiOptions;
            _catalogReader = catalogReader;
            _tapsiApiClient = tapsiApiClient;
            _qaSink = qaSink;
            _runLock = runLock;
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

#endregion

        public async Task StartAsync(CommandLineArgs dataArg)
        {
            var runId = Guid.NewGuid().ToString("N");
            using var runScope = LogContext.PushProperty("RunId", runId);

            var tapsiApiOptions = _tapsiApiOptions.Value;
            var runMode = dataArg.RunMode;
            if (tapsiApiOptions.DryRun && runMode == TapsiRunMode.Live)
            {
                runMode = TapsiRunMode.QA;
            }

            TapsiApiGuard.SetMode(runMode);

            _logger.Information(
                "Tapsi Worker.StartAsync entered. RunId={RunId}, RunMode={RunMode}, CommandType={Type}, Count={Count}",
                runId,
                runMode,
                dataArg.Type,
                dataArg.Count);

            // P1: Acquire run lock to prevent concurrent instances
            var lockAcquired = await _runLock.TryAcquireAsync();
            if (!lockAcquired)
            {
                _logger.Error(
                    "Tapsi Worker: Failed to acquire run lock. Another instance may be running. LockFile={LockFilePath}",
                    _runLock.LockFilePath);
                throw new InvalidOperationException(
                    $"Cannot start TapsiShop Worker: another instance is already running. Lock file: {_runLock.LockFilePath}");
            }
            _logger.Information("Tapsi Worker: Run lock acquired. LockFile={LockFilePath}", _runLock.LockFilePath);

            try
            {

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
            int skippedUnchanged = 0;
            int duplicateSkus = 0;
            int apiRequestSuccesses = 0;
            int apiRequestFailures = 0;
            int itemSuccessCount = 0;
            int itemFailureCount = 0;
            int authErrorCount = 0;
            int validationErrorCount = 0;
            int transientErrorCount = 0;
            int unknownErrorCount = 0;
            var pricingOptions = _pricingOptions.Value;
            if (!pricingOptions.Enabled)
            {
                _logger.Warning("Tapsi Worker: Pricing is disabled via TapsiPricing.Enabled. Exiting.");
                await ReturnMenuQuit();
                return;
            }

            _logger.Information(
                "Tapsi Worker running in price-update mode. ProfitPercent={ProfitPercent}, CommissionPercent={CommissionPercent}, MinProfitPercent={MinProfitPercent}, FixedCostRial={FixedCostRial}, RoundingStepRial={RoundingStepRial}, OriginalPriceExtraPercent={OriginalPriceExtraPercent}",
                pricingOptions.ProfitPercent,
                pricingOptions.CommissionPercent,
                pricingOptions.MinProfitPercent,
                pricingOptions.FixedCostRial,
                pricingOptions.RoundingStepRial,
                pricingOptions.OriginalPriceExtraPercent);

            if (runMode == TapsiRunMode.Verify)
            {
                _logger.Information("Tapsi Worker: Verify mode requested; skipping price updates.");
                return;
            }

            var pushOnlyDiffs = dataArg.PushOnlyDiffs || tapsiApiOptions.PushOnlyDiffs;
            var diffTolerance = dataArg.DiffToleranceRial ?? tapsiApiOptions.DiffToleranceRial;
            var updateBatchSize = Math.Max(1, tapsiApiOptions.BatchSize);
            var report = new TapsiRunReport
            {
                RunId = runId,
                Mode = runMode.ToString(),
                StartedAt = DateTimeOffset.UtcNow
            };
            var reportRowsBySku = new Dictionary<string, TapsiUpdateReportRow>(StringComparer.OrdinalIgnoreCase);

            _logger.Information(
                "Tapsi Worker settings: BatchSize={BatchSize}, PushOnlyDiffs={PushOnlyDiffs}, DiffToleranceRial={DiffToleranceRial}, DryRun={DryRun}, ApiEnabled={ApiEnabled}",
                updateBatchSize,
                pushOnlyDiffs,
                diffTolerance,
                tapsiApiOptions.DryRun,
                tapsiApiOptions.Enabled);
            var apiEnabled = tapsiApiOptions.Enabled && !tapsiApiOptions.DryRun && TapsiApiGuard.IsApiCallAllowed;

            // load live snapshot from Tapsi instead of local state file
            IReadOnlyDictionary<string, TapsiCatalogItem> currentCatalog;
            try
            {
                currentCatalog = await _catalogReader.GetCurrentBySkuAsync();
            }
            catch (Exception ex)
            {
                _logger.Error(ex, "Tapsi Worker: Failed to fetch Tapsi product snapshot. Aborting run to avoid partial updates.");
                await ReturnMenuQuit();
                return;
            }

            var previousManagedSkus = new HashSet<string>(currentCatalog.Keys, StringComparer.OrdinalIgnoreCase);
            var currentManagedSkus = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            var nextStateSkus = new Dictionary<string, TapsiSkuState>(StringComparer.OrdinalIgnoreCase);
            var seenSkus = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            // P0-1: Run-level dedupe for QA rows - prevents duplicate rows per SKU in the same run
            var qaWrittenSkus = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            int qaSinkFailures = 0;

            if (pricingOptions.ResetAllStockBeforeUpdate)
            {
                _logger.Information("Tapsi Worker: ResetAllStockBeforeUpdate is enabled but state persistence removed. Skipping initial reset.");
            }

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

                var statusIndex = _settings.StatusColumn;
                var rowsWithIndex = dataList
                    .Select((row, idx) => new { Row = row, RowIndex = idx + 1 })
                    .ToList();

                IEnumerable<(List<object> Row, int RowIndex)> query = rowsWithIndex
                    .Skip(1)
                    .Where(q => IsStatusOk(q.Row, statusIndex))
                    .Select(q => (q.Row, q.RowIndex));

                var filteredRows = query.ToList();

                _logger.Information(
                    "Tapsi Worker: Filtered rows. FilteredRowCount={FilteredRowCount}, StatusColumn={StatusColumn}",
                    filteredRows.Count,
                    _settings.StatusColumn);

                int index = 1;
                var totalTasks = filteredRows.Count == 0 ? 1 : filteredRows.Count;

                for (int i = 0; i < filteredRows.Count; i += updateBatchSize)
                {
                    List<product> products = new List<product>();
                    var pricingInputsBySku = new Dictionary<string, TapsiPricingInput>(StringComparer.OrdinalIgnoreCase);
                    var batchSkus = new List<string>();
                    var newList = filteredRows.Skip(i).Take(updateBatchSize).ToList();
                    _logger.Information(
                        "Tapsi Worker: Processing batch {BatchIndex} with {BatchSize} rows.",
                        i / updateBatchSize + 1,
                        newList.Count);
                    foreach (var (row, rowIndexValue) in newList)
                    {
                        var pricingInput = await _pricingInputMapper.MapAsync(row, rowIndexValue);
                        if (pricingInput == null)
                        {
                            skippedRows++;
                            progress.Report((double)((index * 100) / totalTasks) / 100);
                            index++;
                            continue;
                        }

                        // Track for QA sink
                        batchSkus.Add(pricingInput.Sku);
                        pricingInputsBySku[pricingInput.Sku] = pricingInput;

                        currentManagedSkus.Add(pricingInput.Sku);

                        if (!seenSkus.Add(pricingInput.Sku))
                        {
                            duplicateSkus++;
                            skippedRows++;
                            _logger.Warning("Tapsi Worker: Duplicate SKU={Sku} encountered; skipping duplicate row.", pricingInput.Sku);
                            EnsureReportRow(report, reportRowsBySku, pricingInput.Sku, 0, 0, pricingInput.Stock, "Skipped", "DuplicateSku", null);
                            progress.Report((double)((index * 100) / totalTasks) / 100);
                            index++;
                            continue;
                        }

                        var priceResult = _pricingEngine.Calculate(pricingInput);
                        if (priceResult == null)
                        {
                            skippedRows++;
                            EnsureReportRow(report, reportRowsBySku, pricingInput.Sku, 0, 0, pricingInput.Stock, "Skipped", "NoPricingResult", null);
                            progress.Report((double)((index * 100) / totalTasks) / 100);
                            index++;
                            continue;
                        }

                        var extraPercent = pricingOptions.OriginalPriceExtraPercent;
                        var specialValue = TapsiPriceNormalizer.ToLongRial(
                            priceResult.SpecialPriceRial,
                            TapsiPriceNormalizer.MinimumMultiple);
                        var priceValue = TapsiPriceNormalizer.ToLongRial(
                            specialValue * (1m + extraPercent / 100m),
                            TapsiPriceNormalizer.MinimumMultiple);
                        var stockValue = pricingInput.Stock;

                        if (pushOnlyDiffs &&
                            currentCatalog.TryGetValue(pricingInput.Sku, out var current) &&
                            !IsDiffBeyondTolerance(current, priceValue, specialValue, stockValue, diffTolerance))
                        {
                            skippedUnchanged++;
                            _logger.Information("Tapsi Worker: Skipped unchanged SKU={Sku} based on Tapsi snapshot.", pricingInput.Sku);
                            EnsureReportRow(report, reportRowsBySku, pricingInput.Sku, priceValue, specialValue, stockValue, "Skipped", "NoDiff", null);
                            progress.Report((double)((index * 100) / totalTasks) / 100);
                            index++;
                            continue;
                        }

                        var referenceCode = GenerateReferenceCode(runId, pricingInput.Sku, "update");
                        product product = new product
                        {
                            price = priceValue,
                            specialprice = specialValue,
                            id = pricingInput.Sku,
                            stock = stockValue,
                            referenceCode = referenceCode
                        };

                        products.Add(product);
                        updatedCount++;
                        processedRows++;
                        EnsureReportRow(report, reportRowsBySku, pricingInput.Sku, priceValue, specialValue, stockValue, "Queued", null, referenceCode);

                        var suppliersSummary = pricingInput.SupplierCandidates.Any()
                            ? string.Join(", ", pricingInput.SupplierCandidates.Select(candidate =>
                                $"{candidate.SupplierName}(active={candidate.IsActive},link={candidate.LinkPresent},dbRows={candidate.DbRowsFound},price={(candidate.MinPriceToman?.ToString("0", CultureInfo.InvariantCulture) ?? "n/a")})"))
                            : "none";
                        var profileKey = pricingInput.CategoryProfile?.CategoryKey ?? pricingInput.CategoryKey;

                        _logger.Information(
                            "Tapsi pricing audit: HSIN={Hsin}, SKU={Sku}, CategoryName={CategoryName}, CategoryKey={CategoryKey}, ProfileKey={ProfileKey}, Suppliers={Suppliers}, ChosenSupplier={ChosenSupplier}, ChosenPriceToman={ChosenPriceToman}, SupplierCostRial={SupplierCostRial}, SpecialPrice={SpecialPrice}, OriginalPrice={OriginalPrice}, Stock={Stock}, ReferenceCode={ReferenceCode}",
                            pricingInput.Hsin ?? string.Empty,
                            pricingInput.Sku,
                            pricingInput.RawCategoryName ?? string.Empty,
                            pricingInput.CategoryKey,
                            profileKey,
                            suppliersSummary,
                            pricingInput.ChosenSupplierName,
                            pricingInput.ChosenSupplierPriceToman,
                            priceResult.SupplierPriceRial,
                            specialValue,
                            priceValue,
                            pricingInput.Stock,
                            referenceCode);

                        progress.Report((double)((index * 100) / totalTasks) / 100);
                        index++;
                    }

                    // P0-2: Always-write semantics - build QA rows BEFORE API call to capture intent
                    // even if API throws an exception
                    List<TapsiQaRow>? qaRows = null;
                    Exception? apiException = null;

                    if (products.Count > 0)
                    {
                        var tapsiProduct = new TapsiProductViewModel { products = products };
                        if (!apiEnabled)
                        {
                            _logger.Information("Tapsi Worker: API disabled or QA mode. Would send {ProductCount} products in this batch.", products.Count);
                            foreach (var p in products)
                            {
                                UpdateReportOutcome(reportRowsBySku, p.id, "DryRun", "ApiDisabledOrQa", null, null, null);
                            }
                        }
                        else
                        {
                            try
                            {
                                var (parsed, rtn, requestSucceeded, statusCode) = await UpdateProductAsync(tapsiProduct, CancellationToken.None);
                                _logger.Information(
                                    "Tapsi Worker: UpdateProductAsync returned for batch. ProductCount={ProductCount}, StatusCode={StatusCode}",
                                    products.Count,
                                    statusCode);

                                messageList.Add(rtn);

                                var now = DateTimeOffset.UtcNow;
                                if (requestSucceeded)
                                {
                                    apiRequestSuccesses++;
                                    var (successItems, failedItems) = ApplyUpdateResponse(parsed, products, reportRowsBySku, nextStateSkus, now);
                                    itemSuccessCount += successItems;
                                    itemFailureCount += failedItems;
                                }
                                else
                                {
                                    apiRequestFailures++;
                                    CountStatusCategory(statusCode, ref authErrorCount, ref validationErrorCount, ref transientErrorCount, ref unknownErrorCount);
                                    foreach (var p in products)
                                    {
                                        UpdateReportOutcome(reportRowsBySku, p.id, "Failed", $"HTTP {(int)statusCode} {statusCode}", null, null, null);
                                    }
                                    itemFailureCount += products.Count;
                                }
                            }
                            catch (Exception ex)
                            {
                                // P0-2: Capture exception but continue to write QA rows
                                apiException = ex;
                                apiRequestFailures++;
                                unknownErrorCount++;
                                _logger.Error(ex, "Tapsi Worker: UpdateProductAsync threw exception for batch {BatchIndex}", i / updateBatchSize + 1);

                                // Mark all products as EXCEPTION in report
                                var shortError = TruncateExceptionMessage(ex);
                                foreach (var p in products)
                                {
                                    UpdateReportOutcome(reportRowsBySku, p.id, "EXCEPTION", shortError, null, null, null);
                                }
                                itemFailureCount += products.Count;
                            }
                        }
                    }

                    // P0-2: Always write QA rows, even if API threw (finally-like semantics)
                    if (batchSkus.Count > 0)
                    {
                        qaRows = BuildQaRowsFromBatch(runId, runMode, batchSkus, reportRowsBySku, pricingInputsBySku);

                        // P0-1: Dedupe - filter out SKUs already written in this run
                        var rowsBeforeDedupe = qaRows.Count;
                        qaRows = qaRows.Where(r => !qaWrittenSkus.Contains(r.Sku)).ToList();
                        var duplicatesSkipped = rowsBeforeDedupe - qaRows.Count;

                        if (duplicatesSkipped > 0)
                        {
                            _logger.Information(
                                "QaSink: Batch {BatchIndex} dedupe: rowsBefore={RowsBefore}, rowsAfter={RowsAfter}, duplicatesSkipped={DuplicatesSkipped}",
                                i / updateBatchSize + 1,
                                rowsBeforeDedupe,
                                qaRows.Count,
                                duplicatesSkipped);
                        }

                        if (qaRows.Count > 0)
                        {
                            try
                            {
                                var sinkResult = await _qaSink.SaveAsync(qaRows);
                                if (sinkResult.Success)
                                {
                                    // Track written SKUs for dedupe
                                    foreach (var row in qaRows)
                                    {
                                        qaWrittenSkus.Add(row.Sku);
                                    }

                                    _logger.Information(
                                        "QaSink: Batch {BatchIndex} wrote {RowCount} rows in {DurationMs}ms",
                                        i / updateBatchSize + 1,
                                        sinkResult.RowsWritten,
                                        sinkResult.Duration.TotalMilliseconds);
                                }
                                else
                                {
                                    qaSinkFailures++;
                                    _logger.Warning(
                                        "QaSink: Batch {BatchIndex} failed to write {RowCount} rows. Error={Error}",
                                        i / updateBatchSize + 1,
                                        qaRows.Count,
                                        sinkResult.Error);

                                    // Fail-fast in QA mode; fallback to CSV in Live mode
                                    if (runMode == TapsiRunMode.QA)
                                    {
                                        _logger.Error("QaSink: Aborting run in QA mode due to sink failure");
                                        throw new InvalidOperationException($"QA sink failed: {sinkResult.Error}");
                                    }
                                    else
                                    {
                                        // P1: Write fallback CSV in LIVE mode when Google Sheets fails
                                        var fallbackPath = TapsiFallbackCsvWriter.WriteFallbackCsv(qaRows, runId);
                                        if (fallbackPath != null)
                                        {
                                            _logger.Warning(
                                                "QaSink: Wrote fallback CSV to {FallbackPath} for batch {BatchIndex}",
                                                fallbackPath,
                                                i / updateBatchSize + 1);
                                        }
                                    }
                                }
                            }
                            catch (InvalidOperationException)
                            {
                                throw; // Re-throw fail-fast exception
                            }
                            catch (Exception ex)
                            {
                                qaSinkFailures++;
                                _logger.Error(ex, "QaSink: Unexpected error writing batch {BatchIndex}", i / updateBatchSize + 1);
                                if (runMode == TapsiRunMode.QA)
                                {
                                    throw;
                                }
                                else
                                {
                                    // P1: Write fallback CSV in LIVE mode when Google Sheets fails
                                    var fallbackPath = TapsiFallbackCsvWriter.WriteFallbackCsv(qaRows, runId);
                                    if (fallbackPath != null)
                                    {
                                        _logger.Warning(
                                            "QaSink: Wrote fallback CSV to {FallbackPath} for batch {BatchIndex} after exception",
                                            fallbackPath,
                                            i / updateBatchSize + 1);
                                    }
                                }
                            }
                        }
                    }

                    // Re-throw API exception after QA rows are written
                    if (apiException != null && runMode == TapsiRunMode.QA)
                    {
                        throw apiException;
                    }

                    if (tapsiApiOptions.DelayBetweenBatchesMs > 0 && i + updateBatchSize < filteredRows.Count)
                    {
                        await Task.Delay(tapsiApiOptions.DelayBetweenBatchesMs);
                    }
                }

                var toDisable = previousManagedSkus
                    .Except(currentManagedSkus, StringComparer.OrdinalIgnoreCase)
                    .ToList();

                _logger.Information(
                    "Tapsi Worker: Cycle summary. CurrentManaged={CurrentManaged}, ToUpdate={ToUpdate}, SkippedUnchanged={SkippedUnchanged}, ToDisable={ToDisable}",
                    currentManagedSkus.Count,
                    updatedCount,
                    skippedUnchanged,
                    toDisable.Count);

                if (toDisable.Count > 0)
                {
                    _logger.Information("Tapsi Worker: Disabling {Count} SKUs missing from current sheet.", toDisable.Count);
                    if (!apiEnabled)
                    {
                        _logger.Information("Tapsi Worker: API disabled or QA mode. Would disable SKUs: {SkuList}", string.Join(", ", toDisable));
                        foreach (var sku in toDisable)
                        {
                            UpdateReportOutcome(reportRowsBySku, sku, "DryRun", "DisableMissingFromSheet", null, null, null);
                        }
                    }
                    else
                    {
                        for (int d = 0; d < toDisable.Count; d += updateBatchSize)
                        {
                            var batch = toDisable.Skip(d).Take(updateBatchSize).ToList();
                            var disableProducts = new List<product>();
                            foreach (var sku in batch)
                            {
                                // use snapshot if available otherwise use defaults
                                if (currentCatalog.TryGetValue(sku, out var current))
                                {
                                    var referenceCode = GenerateReferenceCode(runId, sku, "disable");
                                    disableProducts.Add(new product
                                    {
                                        id = sku,
                                        stock = 0,
                                        price = TapsiPriceNormalizer.ToLongRial(current.OriginalPriceRial, TapsiPriceNormalizer.MinimumMultiple),
                                        specialprice = TapsiPriceNormalizer.ToLongRial(current.FinalPriceRial, TapsiPriceNormalizer.MinimumMultiple),
                                        referenceCode = referenceCode
                                    });
                                    EnsureReportRow(
                                        report,
                                        reportRowsBySku,
                                        sku,
                                        TapsiPriceNormalizer.ToLongRial(current.OriginalPriceRial, TapsiPriceNormalizer.MinimumMultiple),
                                        TapsiPriceNormalizer.ToLongRial(current.FinalPriceRial, TapsiPriceNormalizer.MinimumMultiple),
                                        0,
                                        "Queued",
                                        "DisableMissingFromSheet",
                                        referenceCode);
                                }
                                else
                                {
                                    var referenceCode = GenerateReferenceCode(runId, sku, "disable");
                                    disableProducts.Add(new product
                                    {
                                        id = sku,
                                        stock = 0,
                                        price = 0,
                                        specialprice = 0,
                                        referenceCode = referenceCode
                                    });
                                    EnsureReportRow(report, reportRowsBySku, sku, 0, 0, 0, "Queued", "DisableMissingFromSheet", referenceCode);
                                }
                            }

                            var tapsiProduct = new TapsiProductViewModel { products = disableProducts };
                            var (parsed, rtn, requestSucceeded, statusCode) = await UpdateProductAsync(tapsiProduct, CancellationToken.None);
                            messageList.Add(rtn);
                            _logger.Information(
                                "Tapsi Worker: Disabled batch {BatchIndex} with {BatchSize} SKUs.",
                                d / updateBatchSize + 1,
                                disableProducts.Count);

                            var now = DateTimeOffset.UtcNow;
                            if (requestSucceeded)
                            {
                                apiRequestSuccesses++;
                                var (successItems, failedItems) = ApplyUpdateResponse(parsed, disableProducts, reportRowsBySku, null, now);
                                itemSuccessCount += successItems;
                                itemFailureCount += failedItems;
                            }
                            else
                            {
                                apiRequestFailures++;
                                CountStatusCategory(statusCode, ref authErrorCount, ref validationErrorCount, ref transientErrorCount, ref unknownErrorCount);
                                foreach (var p in disableProducts)
                                {
                                    UpdateReportOutcome(reportRowsBySku, p.id, "Failed", $"HTTP {(int)statusCode} {statusCode}", null, null, null);
                                }
                                itemFailureCount += disableProducts.Count;
                            }

                            if (tapsiApiOptions.DelayBetweenBatchesMs > 0 && d + updateBatchSize < toDisable.Count)
                            {
                                await Task.Delay(tapsiApiOptions.DelayBetweenBatchesMs);
                            }
                        }
                    }
                }

                foreach (var sku in currentManagedSkus)
                {
                    if (!nextStateSkus.ContainsKey(sku) && currentCatalog.TryGetValue(sku, out var current))
                    {
                        nextStateSkus[sku] = new TapsiSkuState
                        {
                            Price = TapsiPriceNormalizer.ToLongRial(current.OriginalPriceRial, TapsiPriceNormalizer.MinimumMultiple),
                            SpecialPrice = TapsiPriceNormalizer.ToLongRial(current.FinalPriceRial, TapsiPriceNormalizer.MinimumMultiple),
                            Stock = current.Stock,
                            LastAppliedAt = DateTimeOffset.UtcNow
                        };
                    }
                }

                // no local state persistence; snapshot-driven run only
                report.FinishedAt = DateTimeOffset.UtcNow;
                if (tapsiApiOptions.ReportEnabled && report.Rows.Count > 0)
                {
                    var reportPath = TapsiReportWriter.WriteUpdateReport(report, tapsiApiOptions.ReportDirectory, tapsiApiOptions.ReportPrefix);
                    if (!string.IsNullOrWhiteSpace(reportPath))
                    {
                        _logger.Information("Tapsi Worker: Run report written to {ReportPath}", reportPath);
                    }
                }

                _logger.Information(
                    "Tapsi Worker summary: Updated={UpdatedCount}, SkippedUnchanged={SkippedUnchanged}, Skipped={Skipped}, DuplicateSkus={DuplicateSkus}, ApiRequestOk={ApiOk}, ApiRequestFailed={ApiFail}, ItemSuccess={ItemSuccess}, ItemFailed={ItemFailed}, AuthErrors={AuthErrors}, ValidationErrors={ValidationErrors}, TransientErrors={TransientErrors}, UnknownErrors={UnknownErrors}, QaSinkFailures={QaSinkFailures}",
                    updatedCount,
                    skippedUnchanged,
                    skippedRows,
                    duplicateSkus,
                    apiRequestSuccesses,
                    apiRequestFailures,
                    itemSuccessCount,
                    itemFailureCount,
                    authErrorCount,
                    validationErrorCount,
                    transientErrorCount,
                    unknownErrorCount,
                    qaSinkFailures);

                // P1 Fix: Warn if any QA sink failures occurred (observability for debugging)
                if (qaSinkFailures > 0)
                {
                    _logger.Warning(
                        "Tapsi Worker: {QaSinkFailures} QA sink batch(es) failed to write. Some QA rows may be missing from the sheet.",
                        qaSinkFailures);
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
                "Tapsi price update finished. ProcessedRows={ProcessedRows}, SkippedRows={SkippedRows}, FailedRows={FailedRows}",
                processedRows,
                skippedRows,
                failedRows);

            await ReturnMenuQuit();
            }
            finally
            {
                // P1: Always release the run lock
                _runLock.Release();
                _logger.Information("Tapsi Worker: Run lock released.");
            }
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
                var stopwatch = System.Diagnostics.Stopwatch.StartNew();

                for (int i = 0; i < linkList.Count; i += batchSize)
                {
                    var lastValues = linkList.Skip(i).Take(batchSize).ToList();
                    var tasks = new List<Task>();

                    var linkBatchList = lastValues.Skip(i).Take(batchSize).ToList();
                    var batchNumber = i / batchSize + 1;
                    var batchStopwatch = System.Diagnostics.Stopwatch.StartNew();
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
                    batchStopwatch.Stop();
                    _logger.Information(
                        "Tapsi Worker: Cache batch {BatchNumber} completed in {BatchDurationMs} ms.",
                        batchNumber,
                        batchStopwatch.Elapsed.TotalMilliseconds);
                    index += linkBatchList.Count();
                }
                stopwatch.Stop();
                _logger.Information(
                    "Tapsi Worker: FillingCacheAsync completed. DurationMs={DurationMs}.",
                    stopwatch.Elapsed.TotalMilliseconds);
                result = true;
            }
            catch (Exception ex)
            {
                _logger.Error(ex, "Tapsi Worker: FillingCacheAsync failed.");
                result = false;
            }

            return result;
        }

        private async Task<(TapsiUpdateResponse Parsed, Dictionary<ReturnType, List<string>> Messages, bool RequestSucceeded, HttpStatusCode StatusCode)> UpdateProductAsync(
            TapsiProductViewModel tapsiProduct,
            CancellationToken cancellationToken)
        {
            var messageList = new Dictionary<ReturnType, List<string>>();
            var errorMessageList = new List<string>();
            var successMessageList = new List<string>();
            var requestBySku = tapsiProduct.products?.ToDictionary(p => p.id, StringComparer.OrdinalIgnoreCase)
                               ?? new Dictionary<string, product>(StringComparer.OrdinalIgnoreCase);
            var parsed = new TapsiUpdateResponse();
            var statusCode = HttpStatusCode.OK;
            var requestSucceeded = false;

            try
            {
                var productCount = tapsiProduct.products?.Count ?? 0;
                _logger.Information(
                    "Tapsi Worker: Sending Tapsi product update. Endpoint={Endpoint}, ProductCount={Count}",
                    "/web/hub/vendors/v1/products",
                    productCount);

                var response = await _tapsiApiClient.UpdateProductsAsync(tapsiProduct, cancellationToken);
                statusCode = response.StatusCode;
                parsed = TapsiUpdateResponseParser.Parse(response.Payload);

                if (!response.IsSuccessStatusCode)
                {
                    _logger.Error(
                        "Tapsi Worker: Tapsi API update failed. StatusCode={StatusCode}, Body={Body}",
                        response.StatusCode,
                        response.Body);
                    errorMessageList.Add($"HTTP {(int)response.StatusCode} {response.StatusCode}");
                    messageList.Add(ReturnType.Failure, errorMessageList);
                    messageList.Add(ReturnType.Success, successMessageList);
                    return (parsed, messageList, false, response.StatusCode);
                }

                if (parsed.Items.Count == 0)
                {
                    _logger.Warning("Tapsi Worker: Update response contained no per-item data.");
                }

                requestSucceeded = true;

                var failureItems = parsed.Items.Where(item => !item.Status).ToList();
                foreach (var failure in failureItems)
                {
                    var sku = failure.Sku ?? failure.Id ?? string.Empty;
                    requestBySku.TryGetValue(sku, out var requested);

                    var messages = failure.Messages.Count > 0 ? failure.Messages : new List<string> { "Unknown error" };
                    foreach (var msg in messages)
                    {
                        var reversedMessage = ReverseStringWithNumbers(msg);
                        errorMessageList.Add(string.Format(
                            "{0,-20} | {1,-16} | {2,-16} | {3}",
                            sku,
                            failure.CurrentFinalPrice?.ToString("#,##0") ?? "-",
                            requested == null ? "-" : requested.specialprice.ToString("#,##0"),
                            reversedMessage));

                        _logger.Error(
                            "UpdateProduct => Sku={Sku} | ReferenceCode={ReferenceCode} | CurrentOriginalPrice={CurrentOriginalPrice} | CurrentFinalPrice={CurrentFinalPrice} | ErrorMsg={Message}",
                            sku,
                            failure.ReferenceCode ?? string.Empty,
                            failure.CurrentOriginalPrice,
                            failure.CurrentFinalPrice,
                            msg);
                    }
                }

                var successItems = parsed.Items.Where(item => item.Status).ToList();
                _logger.Information(
                    "Tapsi Worker: Tapsi API batch result. SuccessCount={SuccessCount}, FailureCount={FailureCount}",
                    successItems.Count,
                    failureItems.Count);

                foreach (var success in successItems)
                {
                    var sku = success.Sku ?? success.Id ?? string.Empty;
                    requestBySku.TryGetValue(sku, out var requested);
                    if (requested != null)
                    {
                        successMessageList.Add(string.Format(
                            "{0,-20} | {1,-16} | {2,-16} | {3}",
                            sku,
                            success.CurrentFinalPrice?.ToString("#,##0") ?? requested.specialprice.ToString("#,##0"),
                            requested.specialprice.ToString("#,##0"),
                            requested.stock.ToString("#,##0")));
                    }
                }
            }
            catch (Exception ex)
            {
                _logger.Error(ex, "Tapsi Worker: UpdateProductAsync failed.");
                errorMessageList = new List<string>();
                successMessageList = new List<string>();
                statusCode = HttpStatusCode.InternalServerError;
            }

            messageList.Add(ReturnType.Failure, errorMessageList);
            messageList.Add(ReturnType.Success, successMessageList);
            return (parsed, messageList, requestSucceeded, statusCode);
        }

        private static bool IsDiffBeyondTolerance(TapsiCatalogItem current, long targetOriginal, long targetFinal, int targetStock, decimal toleranceRial)
        {
            var tolerance = Math.Max(0m, toleranceRial);
            var originalDiff = Math.Abs(current.OriginalPriceRial - targetOriginal);
            var finalDiff = Math.Abs(current.FinalPriceRial - targetFinal);
            var stockDiff = current.Stock != targetStock;
            return originalDiff > tolerance || finalDiff > tolerance || stockDiff;
        }

        private static void EnsureReportRow(
            TapsiRunReport report,
            Dictionary<string, TapsiUpdateReportRow> reportRowsBySku,
            string sku,
            long targetOriginal,
            long targetFinal,
            int targetStock,
            string outcome,
            string? reason,
            string? referenceCode)
        {
            if (string.IsNullOrWhiteSpace(sku))
            {
                return;
            }

            if (!reportRowsBySku.TryGetValue(sku, out var row))
            {
                row = new TapsiUpdateReportRow
                {
                    Sku = sku,
                    TargetOriginalPriceRial = targetOriginal,
                    TargetFinalPriceRial = targetFinal,
                    TargetStock = targetStock,
                    Outcome = outcome,
                    Reason = reason,
                    ReferenceCode = referenceCode
                };

                report.Rows.Add(row);
                reportRowsBySku[sku] = row;
                return;
            }

            if (targetOriginal > 0)
            {
                row.TargetOriginalPriceRial = targetOriginal;
            }

            if (targetFinal > 0)
            {
                row.TargetFinalPriceRial = targetFinal;
            }

            row.TargetStock = targetStock;

            if (!string.IsNullOrWhiteSpace(outcome))
            {
                row.Outcome = outcome;
            }

            if (!string.IsNullOrWhiteSpace(reason))
            {
                row.Reason = reason;
            }

            if (!string.IsNullOrWhiteSpace(referenceCode))
            {
                row.ReferenceCode = referenceCode;
            }
        }

        private static void UpdateReportOutcome(
            Dictionary<string, TapsiUpdateReportRow> reportRowsBySku,
            string sku,
            string outcome,
            string? reason,
            decimal? currentOriginal,
            decimal? currentFinal,
            int? currentStock)
        {
            if (string.IsNullOrWhiteSpace(sku))
            {
                return;
            }

            if (!reportRowsBySku.TryGetValue(sku, out var row))
            {
                return;
            }

            row.Outcome = outcome;
            if (!string.IsNullOrWhiteSpace(reason))
            {
                row.Reason = reason;
            }

            if (currentOriginal.HasValue)
            {
                row.CurrentOriginalPriceRial = currentOriginal.Value;
            }

            if (currentFinal.HasValue)
            {
                row.CurrentFinalPriceRial = currentFinal.Value;
            }

            if (currentStock.HasValue)
            {
                row.CurrentStock = currentStock.Value;
            }
        }

        private static (int Success, int Failure) ApplyUpdateResponse(
            TapsiUpdateResponse response,
            IReadOnlyList<product> requestProducts,
            Dictionary<string, TapsiUpdateReportRow> reportRowsBySku,
            Dictionary<string, TapsiSkuState>? nextStateSkus,
            DateTimeOffset appliedAt)
        {
            var requestBySku = requestProducts.ToDictionary(p => p.id, StringComparer.OrdinalIgnoreCase);
            var matched = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            var successCount = 0;
            var failureCount = 0;

            foreach (var item in response.Items)
            {
                var sku = item.Sku ?? item.Id ?? string.Empty;
                if (string.IsNullOrWhiteSpace(sku))
                {
                    continue;
                }

                matched.Add(sku);
                requestBySku.TryGetValue(sku, out var requested);

                if (item.Status)
                {
                    successCount++;
                    UpdateReportOutcome(reportRowsBySku, sku, "Success", null, item.CurrentOriginalPrice, item.CurrentFinalPrice, item.CurrentOnHandQuantity);

                    if (nextStateSkus != null && requested != null)
                    {
                        var price = (long)(item.CurrentOriginalPrice ?? requested.price);
                        var special = (long)(item.CurrentFinalPrice ?? requested.specialprice);
                        var stock = item.CurrentOnHandQuantity ?? requested.stock;

                        nextStateSkus[sku] = new TapsiSkuState
                        {
                            Price = price,
                            SpecialPrice = special,
                            Stock = stock,
                            LastAppliedAt = appliedAt
                        };
                    }
                }
                else
                {
                    failureCount++;
                    var reason = item.Messages.Count > 0 ? string.Join("; ", item.Messages) : "Rejected";
                    UpdateReportOutcome(reportRowsBySku, sku, "Failed", reason, item.CurrentOriginalPrice, item.CurrentFinalPrice, item.CurrentOnHandQuantity);
                }
            }

            foreach (var sku in requestBySku.Keys)
            {
                if (matched.Contains(sku))
                {
                    continue;
                }

                failureCount++;
                UpdateReportOutcome(reportRowsBySku, sku, "Failed", "MissingResponseItem", null, null, null);
            }

            return (successCount, failureCount);
        }

        /// <summary>
        /// Builds QA rows from report rows for a batch of SKUs.
        /// </summary>
        private static List<TapsiQaRow> BuildQaRowsFromBatch(
            string runId,
            TapsiRunMode mode,
            IEnumerable<string> batchSkus,
            Dictionary<string, TapsiUpdateReportRow> reportRowsBySku,
            Dictionary<string, TapsiPricingInput>? pricingInputsBySku = null)
        {
            var qaRows = new List<TapsiQaRow>();

            foreach (var sku in batchSkus)
            {
                if (!reportRowsBySku.TryGetValue(sku, out var reportRow))
                {
                    continue;
                }

                var qaRow = new TapsiQaRow
                {
                    RunId = runId,
                    TimestampUtc = DateTimeOffset.UtcNow,
                    TimestampLocal = ToTehranTime(DateTimeOffset.UtcNow),
                    Sku = reportRow.Sku,
                    ReferenceCode = reportRow.ReferenceCode,
                    TargetOriginalPriceRial = reportRow.TargetOriginalPriceRial,
                    TargetSpecialPriceRial = reportRow.TargetFinalPriceRial,
                    TargetStock = reportRow.TargetStock,
                    ApiResult = reportRow.Outcome,
                    ApiMessage = reportRow.Reason,
                    RemoteOriginalPriceRial = reportRow.CurrentOriginalPriceRial,
                    RemoteSpecialPriceRial = reportRow.CurrentFinalPriceRial,
                    RemoteStock = reportRow.CurrentStock,
                    GuardVerdict = mode == TapsiRunMode.QA ? "DryRun" : "Allowed",
                    GuardReason = mode == TapsiRunMode.QA ? "QAMode" : null
                };

                // Enrich with pricing input data if available
                if (pricingInputsBySku != null && pricingInputsBySku.TryGetValue(sku, out var pricingInput))
                {
                    qaRow.Hsin = pricingInput.Hsin;
                    qaRow.SupplierName = pricingInput.ChosenSupplierName;
                    qaRow.SupplierPriceToman = pricingInput.ChosenSupplierPriceToman;
                    qaRow.SupplierPriceRial = (pricingInput.ChosenSupplierPriceToman ?? 0) * 10;
                    qaRow.CategoryKey = pricingInput.CategoryKey;
                    // CrawledAt not available in TapsiPricingInput
                }

                // Detect diff
                if (reportRow.CurrentOriginalPriceRial.HasValue || reportRow.CurrentFinalPriceRial.HasValue)
                {
                    var originalDiff = reportRow.CurrentOriginalPriceRial.HasValue &&
                                       Math.Abs(reportRow.CurrentOriginalPriceRial.Value - reportRow.TargetOriginalPriceRial) > 0;
                    var finalDiff = reportRow.CurrentFinalPriceRial.HasValue &&
                                    Math.Abs(reportRow.CurrentFinalPriceRial.Value - reportRow.TargetFinalPriceRial) > 0;
                    var stockDiff = reportRow.CurrentStock.HasValue && reportRow.CurrentStock.Value != reportRow.TargetStock;
                    qaRow.DiffDetected = (originalDiff || finalDiff || stockDiff) ? 1 : 0;
                }

                // Set success flag based on outcome
                qaRow.IsSuccess = reportRow.Outcome == "Success" || reportRow.Outcome == "DryRun";

                // Build error flags
                var errorFlags = new List<string>();
                if (reportRow.Outcome == "Skipped")
                {
                    errorFlags.Add("SKIPPED");
                    if (!string.IsNullOrEmpty(reportRow.Reason))
                    {
                        errorFlags.Add(reportRow.Reason.ToUpperInvariant().Replace(" ", "_"));
                    }
                }
                else if (reportRow.Outcome == "Failed")
                {
                    errorFlags.Add("API_ERROR");
                }

                qaRow.ErrorFlag = string.Join("|", errorFlags);

                qaRows.Add(qaRow);
            }

            return qaRows;
        }

        private static DateTimeOffset ToTehranTime(DateTimeOffset utc)
        {
            try
            {
                var tehranZone = TimeZoneInfo.FindSystemTimeZoneById("Iran Standard Time");
                return TimeZoneInfo.ConvertTime(utc, tehranZone);
            }
            catch
            {
                // Fallback: UTC+3:30
                return utc.ToOffset(TimeSpan.FromHours(3.5));
            }
        }

        /// <summary>
        /// P0-2: Truncates exception message for QA row storage.
        /// </summary>
        private static string TruncateExceptionMessage(Exception ex, int maxLength = 200)
        {
            var message = ex.Message ?? ex.GetType().Name;
            if (message.Length > maxLength)
            {
                message = message.Substring(0, maxLength - 3) + "...";
            }
            return message;
        }

        /// <summary>
        /// P0-3: Generates a deterministic reference code for a given run, SKU, and action.
        /// Format: {runId}:{sku}:{action}
        /// </summary>
        /// <param name="runId">The unique run identifier.</param>
        /// <param name="sku">The product SKU.</param>
        /// <param name="action">The action type: "update", "disable", or "verify".</param>
        public static string GenerateReferenceCode(string runId, string sku, string action = "update")
        {
            return $"{runId}:{sku}:{action}";
        }

        private static void CountStatusCategory(
            HttpStatusCode statusCode,
            ref int authErrors,
            ref int validationErrors,
            ref int transientErrors,
            ref int unknownErrors)
        {
            if (statusCode == HttpStatusCode.Unauthorized || statusCode == HttpStatusCode.Forbidden)
            {
                authErrors++;
                return;
            }

            if (statusCode == HttpStatusCode.BadRequest || statusCode == HttpStatusCode.UnprocessableEntity)
            {
                validationErrors++;
                return;
            }

            if (statusCode == HttpStatusCode.RequestTimeout ||
                (int)statusCode == 429 ||
                statusCode == HttpStatusCode.InternalServerError ||
                statusCode == HttpStatusCode.BadGateway ||
                statusCode == HttpStatusCode.ServiceUnavailable ||
                statusCode == HttpStatusCode.GatewayTimeout)
            {
                transientErrors++;
                return;
            }

            unknownErrors++;
        }

        private async Task SetCustomProductCountAsync(CommandLineArgs dataArg)
        {
            var requestedCount = Math.Max(0, dataArg?.Count ?? 0);
            _logger.Information("Tapsi Worker: Custom product count requested. TargetStock={TargetStock}", requestedCount);
            try
            {
                var success = await _clearTapsiStock.ResetAllStockAsync(requestedCount);
                if (success)
                {
                    _logger.Information("Tapsi Worker: Custom stock reset completed. All products set to {TargetStock}.", requestedCount);
                }
                else
                {
                    _logger.Warning("Tapsi Worker: Custom stock reset completed with failures. Operators should retry or inspect logs for details.");
                }
            }
            catch (Exception ex)
            {
                _logger.Error(ex, "Tapsi Worker: Custom stock reset failed for TargetStock={TargetStock}.", requestedCount);
                throw;
            }
        }

        private async Task GetAllShopDataAsync(ShopCreator shopCreator, string link)
        {
            try
            {
                _logger.Information("Tapsi Worker: Caching SnappShop data for link {Link}", link);
                if (_cache.Get<List<ProductShopViewModel>>(link) == null)
                {
                    List<ProductShopViewModel> productList = await shopCreator.GetDataAsync(link);
                    _cache.Set<List<ProductShopViewModel>>(link, productList, DateTimeOffset.UtcNow.AddHours(2));
                }
            }
            catch (Exception ex)
            {
                _logger.Error(ex, "Tapsi Worker: Failed to cache SnappShop data for link {Link}", link);
            }
        }

    }
}
