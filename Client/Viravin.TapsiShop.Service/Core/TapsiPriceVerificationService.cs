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
        private readonly ITapsiSupplierPriceProvider _supplierPriceProvider;
        private readonly IOptions<TapsiPricingOptions> _pricingOptions;
        private readonly TapsiTokenManager _tokenManager;
        private readonly IHttpClientFactory _httpClientFactory;
        private readonly SpreadsheetsResource.ValuesResource _googleSheetValues;
        private readonly GoogleSheetOptions _googleSheetOptions;
        private readonly ILogger _logger = Log.ForContext<TapsiPriceVerificationService>();

        public TapsiPriceVerificationService(
            IOptions<SettingsViewModel> settings,
            GoogleSheetsHelper googleSheetsHelper,
            ITapsiSupplierPriceProvider supplierPriceProvider,
            IOptions<TapsiPricingOptions> pricingOptions,
            TapsiTokenManager tokenManager,
            IHttpClientFactory httpClientFactory,
            IOptions<GoogleSheetOptions> googleSheetOptions)
        {
            _settings = settings.Value;
            _supplierPriceProvider = supplierPriceProvider;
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
                var expectedSkus = await LoadExpectedSkusAsync(cancellationToken);
                _logger.Information("Tapsi verification: loaded {Count} expected SKUs from Google Sheet.", expectedSkus.Count);

                var tapsiProducts = await LoadTapsiProductsAsync(cancellationToken);
                _logger.Information("Tapsi verification: loaded {Count} products from Tapsi.", tapsiProducts.Count);

                foreach (var sku in expectedSkus)
                {
                    if (!tapsiProducts.TryGetValue(sku, out var tapsiItem))
                    {
                        summary.MissingTapsiProductCount++;
                        continue;
                    }

                    var minSupplierPrice = await _supplierPriceProvider.GetMinSupplierPriceRialAsync(sku, cancellationToken);
                    if (!minSupplierPrice.HasValue)
                    {
                        summary.MissingDbPriceCount++;
                        continue;
                    }

                    summary.CheckedSkuCount++;

                    var (expectedPrice, expectedSpecial) = CalculateExpectedPrice(minSupplierPrice.Value, sku);

                    var actualPrice = tapsiItem.OriginalPrice;
                    var actualSpecial = tapsiItem.FinalPrice;

                    if (actualPrice != expectedPrice || actualSpecial != expectedSpecial)
                    {
                        summary.MismatchCount++;

                        var options = _pricingOptions.Value;
                        _logger.Warning(
                            "Tapsi verification mismatch: SKU={Sku}, BaseRial={BaseRial}, ExpectedPrice={ExpectedPrice}, ExpectedSpecial={ExpectedSpecial}, ActualPrice={ActualPrice}, ActualSpecial={ActualSpecial}, CommissionPercent={CommissionPercent}, MinProfitPercent={MinProfitPercent}, FixedCostRial={FixedCostRial}, RoundingStepRial={RoundingStepRial}.",
                            sku,
                            minSupplierPrice.Value,
                            expectedPrice,
                            expectedSpecial,
                            actualPrice,
                            actualSpecial,
                            options.CommissionPercent,
                            options.MinProfitPercent,
                            options.FixedCostRial,
                            options.RoundingStepRial);
                    }
                    else
                    {
                        _logger.Debug(
                            "Tapsi verification OK: SKU={Sku}, Price={Price}, SpecialPrice={SpecialPrice}.",
                            sku,
                            actualPrice,
                            actualSpecial);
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

        private async Task<List<string>> LoadExpectedSkusAsync(CancellationToken cancellationToken)
        {
            var result = new List<string>();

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
                    return await LoadExpectedSkusFromCsvAsync(result, cancellationToken);
                }

                var maxColumns = values.Max(row => row.Count);
                var normalized = values.Select(row =>
                {
                    var filledRow = row.ToList();
                    while (filledRow.Count < maxColumns)
                    {
                        filledRow.Add(string.Empty);
                    }
                    return filledRow;
                }).ToList();

                var skuIndex = _settings.TapsiShopSkuColumn;

                foreach (var (row, rowIndex) in normalized.Select((row, idx) => (row, idx + 1)).Skip(1))
                {
                    if (skuIndex < 0 || skuIndex >= row.Count)
                    {
                        continue;
                    }

                    var sku = row[skuIndex]?.ToString()?.Trim();
                    if (string.IsNullOrWhiteSpace(sku) || sku.Equals("#N/A", StringComparison.OrdinalIgnoreCase))
                    {
                        continue;
                    }

                    result.Add(sku);
                }

                result = result.Distinct(StringComparer.OrdinalIgnoreCase).ToList();
            }
            catch (Exception ex)
            {
                _logger.Error(ex, "Tapsi verification: failed to read expected SKUs from Google Sheet. Falling back to CSV.");
                return await LoadExpectedSkusFromCsvAsync(result, cancellationToken);
            }

            return result;
        }

        private Task<List<string>> LoadExpectedSkusFromCsvAsync(List<string> seed, CancellationToken cancellationToken)
        {
            var result = new List<string>(seed);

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

                var maxColumns = csvRows.Max(row => row.Count);
                var normalized = csvRows.Select(row =>
                {
                    var filledRow = row.ToList();
                    while (filledRow.Count < maxColumns)
                    {
                        filledRow.Add(string.Empty);
                    }
                    return filledRow;
                }).ToList();

                var skuIndex = _settings.TapsiShopSkuColumn;

                foreach (var (row, rowIndex) in normalized.Select((row, idx) => (row, idx + 1)).Skip(1))
                {
                    if (skuIndex < 0 || skuIndex >= row.Count)
                    {
                        continue;
                    }

                    var sku = row[skuIndex]?.ToString()?.Trim();
                    if (string.IsNullOrWhiteSpace(sku) || sku.Equals("#N/A", StringComparison.OrdinalIgnoreCase))
                    {
                        continue;
                    }

                    result.Add(sku);
                }

                result = result.Distinct(StringComparer.OrdinalIgnoreCase).ToList();
                _logger.Information("Tapsi verification: Loaded {Count} SKUs from CSV fallback.", result.Count);
            }
            catch (Exception ex)
            {
                _logger.Error(ex, "Tapsi verification: failed to read expected SKUs from CSV fallback.");
            }

            return Task.FromResult(result);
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

        private (decimal PriceRial, decimal SpecialPriceRial) CalculateExpectedPrice(decimal basePriceRial, string sku)
        {
            var options = _pricingOptions.Value;

            if (basePriceRial <= 0)
            {
                _logger.Warning(
                    "Tapsi verification: base price is not positive. SKU={Sku}, BaseRial={BaseRial}.",
                    sku,
                    basePriceRial);
                return (0m, 0m);
            }

            var commissionRate = options.CommissionPercent / 100m;
            var minProfitRate = options.MinProfitPercent / 100m;

            if (commissionRate >= 1m)
            {
                _logger.Error(
                    "Tapsi verification: invalid commission rate (>=100%). SKU={Sku}, CommissionPercent={CommissionPercent}.",
                    sku,
                    options.CommissionPercent);
                return (0m, 0m);
            }

            var numerator = basePriceRial * (1m + minProfitRate) + options.FixedCostRial;
            var denominator = 1m - commissionRate;
            var rawPrice = numerator / denominator;

            var step = options.RoundingStepRial <= 0 ? 10m : options.RoundingStepRial;
            var roundedRial = Math.Ceiling(rawPrice / step) * step;

            return (roundedRial, roundedRial);
        }
    }
}
