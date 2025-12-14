using Domains.ViewModels.TapsiShop;
using Google.Apis.Sheets.v4;
using Microsoft.Extensions.Options;
using Serilog;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using Viravin.TapsiShop.Service.Helper;
using Viravin.TapsiShop.Service.Options;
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
        private const string ProductsEndpointTemplate = "https://vendorgw.tapsi.shop/web/hub/vendors/v1/products/{0}/{1}";

        private readonly SettingsViewModel _settings;
        private readonly ITapsiPricingInputMapper _pricingInputMapper;
        private readonly ITapsiPricingEngine _pricingEngine;
        private readonly IOptions<TapsiPricingOptions> _pricingOptions;
        private readonly TapsiTokenManager _tokenManager;
        private readonly IHttpClientFactory _httpClientFactory;
        private readonly SpreadsheetsResource.ValuesResource _googleSheetValues;
        private readonly GoogleSheetOptions _googleSheetOptions;
        private readonly ILogger _logger = Log.ForContext<TapsiPriceVerificationService>();

        public TapsiPriceVerificationService(
            IOptions<SettingsViewModel> settings,
            GoogleSheetsHelper googleSheetsHelper,
            ITapsiPricingInputMapper pricingInputMapper,
            ITapsiPricingEngine pricingEngine,
            IOptions<TapsiPricingOptions> pricingOptions,
            TapsiTokenManager tokenManager,
            IHttpClientFactory httpClientFactory,
            IOptions<GoogleSheetOptions> googleSheetOptions)
        {
            _settings = settings.Value;
            _pricingInputMapper = pricingInputMapper;
            _pricingEngine = pricingEngine;
            _pricingOptions = pricingOptions;
            _tokenManager = tokenManager;
            _httpClientFactory = httpClientFactory;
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
                    var expectedSpecial = priceResult.SpecialPriceRial;
                    var expectedPrice = Math.Round(
                        expectedSpecial * (1m + extraPercent / 100m),
                        MidpointRounding.AwayFromZero);

                    var actualPrice = tapsiItem.OriginalPrice;
                    var actualSpecial = tapsiItem.FinalPrice;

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

        private async Task<Dictionary<string, Item>> LoadTapsiProductsAsync(CancellationToken cancellationToken)
        {
            var result = new Dictionary<string, Item>(StringComparer.OrdinalIgnoreCase);

            try
            {
                var pageSize = _settings.TapsiShopGetMethodPageCount;
                if (pageSize <= 0)
                {
                    pageSize = 50;
                }

                var client = _httpClientFactory.CreateClient(nameof(TapsiPriceVerificationService));

                var maxPages = 1000;
                for (var page = 1; page <= maxPages; page++)
                {
                    var endpoint = string.Format(ProductsEndpointTemplate, page, pageSize);
                    var token = await _tokenManager.GetValidTokenAsync(cancellationToken);

                    using var request = new HttpRequestMessage(HttpMethod.Get, endpoint);
                    request.Headers.Add("accept", "text/plain");
                    request.Headers.Add("client-name", "Swagger on HIT.Hastim.Hub.Endpoints.WebApi");
                    request.Headers.Add("client-version", "1.0.0.0");
                    request.Headers.Add("TapsiShop.Hub.Authorization", token);

                    var response = await client.SendAsync(request, cancellationToken);
                    if (response.StatusCode == HttpStatusCode.Unauthorized)
                    {
                        _logger.Warning("Tapsi verification: unauthorized when reading products. Marking token as invalid and retrying once.");
                        await _tokenManager.HandleUnauthorizedAsync();
                        page--;
                        continue;
                    }

                    if (response.StatusCode == HttpStatusCode.BadRequest)
                    {
                        _logger.Information("Tapsi verification: reached end of product pages (BadRequest) at page {Page}.", page);
                        break;
                    }

                    response.EnsureSuccessStatusCode();

                    var body = await response.Content.ReadAsStringAsync(cancellationToken);
                    var options = new JsonSerializerOptions
                    {
                        PropertyNameCaseInsensitive = true
                    };
                    var data = JsonSerializer.Deserialize<TapsiGetProductViewModel>(body, options);

                    if (data?.Success != true || data.Data == null || data.Data.Items == null || data.Data.Items.Count == 0)
                    {
                        _logger.Information("Tapsi verification: no items returned at page {Page}. Ending pagination.", page);
                        break;
                    }

                    _logger.Information(
                        "Tapsi verification: fetched page {Page} with {ItemCount} products from Tapsi.",
                        page,
                        data.Data.Items.Count);

                    foreach (var item in data.Data.Items)
                    {
                        if (string.IsNullOrWhiteSpace(item.Sku))
                        {
                            continue;
                        }

                        result[item.Sku.Trim()] = item;
                    }

                    var totalCount = data.Data.TotalCount;
                    if (page * pageSize >= totalCount)
                    {
                        _logger.Information(
                            "Tapsi verification: reached total count boundary. Page={Page}, PageSize={PageSize}, TotalCount={TotalCount}.",
                            page,
                            pageSize,
                            totalCount);
                        break;
                    }
                }
            }
            catch (Exception ex)
            {
                _logger.Error(ex, "Tapsi verification: failed to load products from Tapsi.");
            }

            return result;
        }
    }
}
