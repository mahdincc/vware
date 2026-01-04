using Domains.ViewModels.TapsiShop;
using Google.Apis.Sheets.v4;
using Microsoft.Extensions.Options;
using Serilog;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Viravin.TapsiShop.Service.Helper;
using Viravin.TapsiShop.Service.Models.TapsiShop;
using Viravin.TapsiShop.Service.Options;
using Viravin.TapsiShop.Service.Services.Interfaces;
using ILogger = Serilog.ILogger;

namespace Viravin.TapsiShop.Service.Core
{
    public class TapsiVerificationSummary
    {
        public int CheckedSkuCount { get; set; }
        public int VerifiedOkCount { get; set; }
        public int MismatchCount { get; set; }
        public int MissingDbPriceCount { get; set; }
        public int MissingTapsiProductCount { get; set; }
    }

    public class TapsiPriceVerificationService
    {
        private readonly SettingsViewModel _settings;
        private readonly ITapsiPricingInputMapper _pricingInputMapper;
        private readonly ITapsiPricingEngine _pricingEngine;
        private readonly IOptions<TapsiPricingOptions> _pricingOptions;
        private readonly ITapsiShopApiClient _tapsiApiClient;
        private readonly SpreadsheetsResource.ValuesResource _googleSheetValues;
        private readonly GoogleSheetOptions _googleSheetOptions;
        private readonly ILogger _logger = Log.ForContext<TapsiPriceVerificationService>();

        public TapsiPriceVerificationService(
            IOptions<SettingsViewModel> settings,
            GoogleSheetsHelper googleSheetsHelper,
            ITapsiPricingInputMapper pricingInputMapper,
            ITapsiPricingEngine pricingEngine,
            IOptions<TapsiPricingOptions> pricingOptions,
            ITapsiShopApiClient tapsiApiClient,
            IOptions<GoogleSheetOptions> googleSheetOptions)
        {
            _settings = settings.Value;
            _pricingInputMapper = pricingInputMapper;
            _pricingEngine = pricingEngine;
            _pricingOptions = pricingOptions;
            _tapsiApiClient = tapsiApiClient;
            _googleSheetValues = googleSheetsHelper.Service.Spreadsheets.Values;
            _googleSheetOptions = googleSheetOptions.Value;
        }

        public async Task<TapsiVerificationSummary> VerifyAsync(CancellationToken cancellationToken = default)
        {
            var summary = new TapsiVerificationSummary();

            if (!_pricingOptions.Value.Enabled)
            {
                _logger.Information("Tapsi verification skipped because pricing is disabled.");
                return summary;
            }

            try
            {
                var expectedSkuRows = await LoadExpectedSkuRowsAsync(cancellationToken);
                _logger.Information("Tapsi verification: loaded {Count} expected SKUs from Google Sheet.", expectedSkuRows.Count);

                var tapsiProducts = await LoadTapsiProductsAsync(cancellationToken);
                _logger.Information("Tapsi verification: loaded {Count} products from Tapsi.", tapsiProducts.Count);

                foreach (var entry in expectedSkuRows)
                {
                    var sku = entry.Key;
                    var (row, rowIndex) = entry.Value;

                    if (!tapsiProducts.TryGetValue(sku, out var tapsiItem))
                    {
                        summary.MissingTapsiProductCount++;
                        continue;
                    }
                    var pricingInput = await _pricingInputMapper.MapAsync(row, rowIndex, cancellationToken);
                    if (pricingInput == null)
                    {
                        summary.MissingDbPriceCount++;
                        continue;
                    }

                    var priceResult = _pricingEngine.Calculate(pricingInput);
                    if (priceResult == null)
                    {
                        summary.MissingDbPriceCount++;
                        continue;
                    }

                    summary.CheckedSkuCount++;

                    var extraPercent = _pricingOptions.Value.OriginalPriceExtraPercent;
                    var expectedSpecial = (decimal)TapsiPriceNormalizer.ToLongRial(
                        priceResult.SpecialPriceRial,
                        TapsiPriceNormalizer.MinimumMultiple);
                    var expectedPrice = (decimal)TapsiPriceNormalizer.ToLongRial(
                        expectedSpecial * (1m + extraPercent / 100m),
                        TapsiPriceNormalizer.MinimumMultiple);

                    var actualPrice = tapsiItem.OriginalPrice ?? 0m;
                    var actualSpecial = tapsiItem.FinalPrice ?? 0m;

                    if (actualPrice != expectedPrice || actualSpecial != expectedSpecial)
                    {
                        summary.MismatchCount++;

                        var options = _pricingOptions.Value;
                        var profile = pricingInput.CategoryProfile;
                        _logger.Warning(
                            "Tapsi verification mismatch: SKU={Sku}, CategoryKey={CategoryKey}, Supplier={Supplier}, BaseRial={BaseRial}, ExpectedOriginal={ExpectedOriginal}, ExpectedDiscounted={ExpectedDiscounted}, ActualOriginal={ActualOriginal}, ActualDiscounted={ActualDiscounted}, ExtraPercent={ExtraPercent}, CommissionRate={CommissionRate}, InfrastructureFeeRate={InfrastructureFeeRate}, TargetMarginPercent={TargetMarginPercent}, FixedCostRial={FixedCostRial}, RoundingStepRial={RoundingStepRial}.",
                            sku,
                            pricingInput.CategoryKey,
                            pricingInput.ChosenSupplierName,
                            pricingInput.SupplierPriceRial,
                            expectedPrice,
                            expectedSpecial,
                            actualPrice,
                            actualSpecial,
                            extraPercent,
                            profile.CommissionRate,
                            profile.InfrastructureFeeRate,
                            profile.TargetMarginPercent,
                            options.FixedCostRial,
                            options.RoundingStepRial);
                    }
                    else
                    {
                        _logger.Debug(
                            "Tapsi verification OK: SKU={Sku}, OriginalPrice={OriginalPrice}, DiscountedPrice={DiscountedPrice}, ExtraPercent={ExtraPercent}.",
                            sku,
                            actualPrice,
                            actualSpecial,
                            extraPercent);
                        summary.VerifiedOkCount++;
                    }
                }
            }
            catch (Exception ex)
            {
                _logger.Error(ex, "Tapsi verification: unexpected error during verification.");
            }

            return summary;
        }

        public async Task<TapsiReconciliationReport> BuildReconciliationReportAsync(
            int topDiffs,
            decimal toleranceRial,
            CancellationToken cancellationToken = default)
        {
            var report = new TapsiReconciliationReport();

            if (!_pricingOptions.Value.Enabled)
            {
                _logger.Information("Tapsi reconciliation skipped because pricing is disabled.");
                return report;
            }

            try
            {
                var expectedSkuRows = await LoadExpectedSkuRowsAsync(cancellationToken);
                _logger.Information("Tapsi reconciliation: loaded {Count} expected SKUs from Google Sheet.", expectedSkuRows.Count);

                var tapsiProducts = await LoadTapsiProductsAsync(cancellationToken);
                _logger.Information("Tapsi reconciliation: loaded {Count} products from Tapsi.", tapsiProducts.Count);

                var diffs = new List<TapsiDriftEntry>();
                var extraPercent = _pricingOptions.Value.OriginalPriceExtraPercent;
                var tolerance = Math.Max(0m, toleranceRial);

                foreach (var entry in expectedSkuRows)
                {
                    var sku = entry.Key;
                    var (row, rowIndex) = entry.Value;

                    if (!tapsiProducts.TryGetValue(sku, out var tapsiItem))
                    {
                        report.MissingTapsiProductCount++;
                        continue;
                    }

                    var pricingInput = await _pricingInputMapper.MapAsync(row, rowIndex, cancellationToken);
                    if (pricingInput == null)
                    {
                        report.MissingDbPriceCount++;
                        continue;
                    }

                    var priceResult = _pricingEngine.Calculate(pricingInput);
                    if (priceResult == null)
                    {
                        report.MissingDbPriceCount++;
                        continue;
                    }

                    report.CheckedSkuCount++;

                    var expectedSpecial = (decimal)TapsiPriceNormalizer.ToLongRial(
                        priceResult.SpecialPriceRial,
                        TapsiPriceNormalizer.MinimumMultiple);
                    var expectedPrice = (decimal)TapsiPriceNormalizer.ToLongRial(
                        expectedSpecial * (1m + extraPercent / 100m),
                        TapsiPriceNormalizer.MinimumMultiple);
                    var expectedStock = pricingInput.Stock;

                    var actualPrice = tapsiItem.OriginalPrice ?? 0m;
                    var actualSpecial = tapsiItem.FinalPrice ?? 0m;
                    var actualStock = tapsiItem.OnHandQuantity ?? 0;

                    var originalDiff = Math.Abs(actualPrice - expectedPrice);
                    var finalDiff = Math.Abs(actualSpecial - expectedSpecial);
                    var stockDiff = Math.Abs(actualStock - expectedStock);

                    if (originalDiff <= tolerance && finalDiff <= tolerance && stockDiff == 0)
                    {
                        report.MatchCount++;
                        continue;
                    }

                    report.MismatchCount++;
                    diffs.Add(new TapsiDriftEntry
                    {
                        Sku = sku,
                        ExpectedOriginalPriceRial = expectedPrice,
                        ExpectedFinalPriceRial = expectedSpecial,
                        ExpectedStock = expectedStock,
                        ActualOriginalPriceRial = actualPrice,
                        ActualFinalPriceRial = actualSpecial,
                        ActualStock = actualStock,
                        OriginalPriceDiffRial = actualPrice - expectedPrice,
                        FinalPriceDiffRial = actualSpecial - expectedSpecial,
                        StockDiff = actualStock - expectedStock
                    });
                }

                var top = Math.Max(1, topDiffs);
                report.TopDiffs = diffs
                    .OrderByDescending(d => Math.Max(Math.Abs(d.OriginalPriceDiffRial), Math.Abs(d.FinalPriceDiffRial)))
                    .ThenByDescending(d => Math.Abs(d.StockDiff))
                    .Take(top)
                    .ToList();
            }
            catch (Exception ex)
            {
                _logger.Error(ex, "Tapsi reconciliation: unexpected error during reconciliation.");
            }

            return report;
        }

        private async Task<Dictionary<string, (List<object> Row, int RowIndex)>> LoadExpectedSkuRowsAsync(CancellationToken cancellationToken)
        {
            var result = new Dictionary<string, (List<object> Row, int RowIndex)>(StringComparer.OrdinalIgnoreCase);

            try
            {
                var range = $"{_settings.SheetName}{_settings.SheetColumnRange}";
                _logger.Information(
                    "Tapsi verification: reading Google Sheet for expected SKUs. SpreadSheetId={Id}, SheetName={SheetName}, Range={Range}",
                    _settings.GoogleSpreadSheetID,
                    _settings.SheetName,
                    range);

                var request = _googleSheetValues.Get(_settings.GoogleSpreadSheetID, range);
                request.ValueRenderOption = SpreadsheetsResource.ValuesResource.GetRequest.ValueRenderOptionEnum.UNFORMATTEDVALUE;
                request.DateTimeRenderOption = SpreadsheetsResource.ValuesResource.GetRequest.DateTimeRenderOptionEnum.FORMATTEDSTRING;
                request.MajorDimension = SpreadsheetsResource.ValuesResource.GetRequest.MajorDimensionEnum.DIMENSIONUNSPECIFIED;

                var response = await request.ExecuteAsync(cancellationToken);
                var values = response.Values;

                if (values == null || values.Count == 0)
                {
                    _logger.Warning("Tapsi verification: Google Sheet returned no rows. Will attempt CSV fallback.");
                    return await LoadExpectedSkuRowsFromCsvAsync(result, cancellationToken);
                }

                var normalized = NormalizeRows(values);
                var skuIndex = _settings.TapsiShopSkuColumn;

                foreach (var (row, rowIndex) in normalized.Select((row, idx) => (row, idx + 1)).Skip(1))
                {
                    var sku = ExtractSku(row, skuIndex);
                    if (string.IsNullOrWhiteSpace(sku))
                    {
                        continue;
                    }

                    result[sku] = (row, rowIndex);
                }
            }
            catch (Exception ex)
            {
                _logger.Error(ex, "Tapsi verification: failed to read expected SKUs from Google Sheet. Falling back to CSV.");
                return await LoadExpectedSkuRowsFromCsvAsync(result, cancellationToken);
            }

            return result;
        }

        private Task<Dictionary<string, (List<object> Row, int RowIndex)>> LoadExpectedSkuRowsFromCsvAsync(
            Dictionary<string, (List<object> Row, int RowIndex)> seed,
            CancellationToken cancellationToken)
        {
            var result = new Dictionary<string, (List<object> Row, int RowIndex)>(seed, StringComparer.OrdinalIgnoreCase);

            try
            {
                var csvPath = _googleSheetOptions?.CsvPath;
                if (string.IsNullOrWhiteSpace(csvPath))
                {
                    csvPath = @"D:\Games\V Ware\codex\VWare\Data\Vware-Robot-DataModel.csv";
                }
                _logger.Warning("Tapsi verification: Google Sheet read FAILED. Falling back to CSV at {Path}.", csvPath);

                var csvRows = RobotDataModelCsvLoader.LoadFromCsv(csvPath);
                if (csvRows.Count == 0)
                {
                    _logger.Warning("Tapsi verification: CSV fallback returned no rows.");
                    return Task.FromResult(result);
                }

                var normalized = NormalizeRows(csvRows);
                var skuIndex = _settings.TapsiShopSkuColumn;

                foreach (var (row, rowIndex) in normalized.Select((row, idx) => (row, idx + 1)).Skip(1))
                {
                    var sku = ExtractSku(row, skuIndex);
                    if (string.IsNullOrWhiteSpace(sku))
                    {
                        continue;
                    }

                    result[sku] = (row, rowIndex);
                }

                _logger.Information("Tapsi verification: Loaded {Count} SKUs from CSV fallback.", result.Count);
            }
            catch (Exception ex)
            {
                _logger.Error(ex, "Tapsi verification: failed to read expected SKUs from CSV fallback.");
            }

            return Task.FromResult(result);
        }

        private static List<List<object>> NormalizeRows(IEnumerable<IList<object>> rows)
        {
            var maxColumns = rows.Max(row => row.Count);
            return rows.Select(row =>
            {
                var filledRow = row.ToList();
                while (filledRow.Count < maxColumns)
                {
                    filledRow.Add(string.Empty);
                }
                return filledRow.Cast<object>().ToList();
            }).ToList();
        }

        private static string? ExtractSku(IReadOnlyList<object> row, int skuIndex)
        {
            if (skuIndex < 0 || skuIndex >= row.Count)
            {
                return null;
            }

            var sku = row[skuIndex]?.ToString()?.Trim();
            if (string.IsNullOrWhiteSpace(sku) || sku.Equals("#N/A", StringComparison.OrdinalIgnoreCase))
            {
                return null;
            }

            return sku;
        }

        private async Task<Dictionary<string, TapsiProductItem>> LoadTapsiProductsAsync(CancellationToken cancellationToken)
        {
            var result = new Dictionary<string, TapsiProductItem>(StringComparer.OrdinalIgnoreCase);

            try
            {
                var pageSize = _settings.TapsiShopGetMethodPageCount;
                if (pageSize <= 0)
                {
                    pageSize = 50;
                }

                var items = await _tapsiApiClient.GetAllProductsAsync(pageSize, cancellationToken);
                foreach (var item in items)
                {
                    if (string.IsNullOrWhiteSpace(item.Sku))
                    {
                        continue;
                    }

                    result[item.Sku.Trim()] = item;
                }

                _logger.Information("Tapsi verification: fetched {Count} products from Tapsi.", result.Count);
            }
            catch (Exception ex)
            {
                _logger.Error(ex, "Tapsi verification: failed to load products from Tapsi.");
            }

            return result;
        }
    }
}
