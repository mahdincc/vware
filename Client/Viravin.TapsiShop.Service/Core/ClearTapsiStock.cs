using Domains.ViewModels.TapsiShop;
using Microsoft.Extensions.Options;
using Serilog;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using Viravin.TapsiShop.Service.Models.TapsiShop;
using Viravin.TapsiShop.Service.Options;
using Viravin.TapsiShop.Service.Services.Interfaces;
using ILogger = Serilog.ILogger;

namespace Viravin.TapsiShop.Service.Core
{
    public class ClearTapsiStock
    {
        private readonly SettingsViewModel _settings;
        private readonly ITapsiShopApiClient _tapsiApiClient;
        private readonly TapsiApiOptions _apiOptions;
        private readonly ILogger _logger = Log.ForContext<ClearTapsiStock>();

        public ClearTapsiStock(
            IOptions<SettingsViewModel> settings,
            ITapsiShopApiClient tapsiApiClient,
            IOptions<TapsiApiOptions> apiOptions)
        {
            _settings = settings.Value;
            _tapsiApiClient = tapsiApiClient;
            _apiOptions = apiOptions?.Value ?? new TapsiApiOptions();
        }

        private async Task<bool> UpdateProductAsync(TapsiProductViewModel tapsiProduct, CancellationToken cancellationToken)
        {
            var productCount = tapsiProduct.products?.Count ?? 0;
            if (!_apiOptions.Enabled || _apiOptions.DryRun)
            {
                _logger.Information("ClearTapsiStock: API disabled or dry-run. Would reset stock for {ProductCount} products.", productCount);
                return false;
            }

            TapsiApiGuard.ValidateApiCall("ClearTapsiStock.UpdateProductAsync");
            var response = await _tapsiApiClient.UpdateProductsAsync(tapsiProduct, cancellationToken);
            if (!response.IsSuccessStatusCode)
            {
                _logger.Error("ClearTapsiStock: Update failed. StatusCode={StatusCode}, Body={Body}", response.StatusCode, response.Body);
                return false;
            }

            var parsed = TapsiUpdateResponseParser.Parse(response.Payload);
            var failed = parsed.Items.Where(item => !item.Status).ToList();
            if (failed.Count > 0)
            {
                _logger.Warning("ClearTapsiStock: {FailureCount} items failed during reset.", failed.Count);
                foreach (var item in failed)
                {
                    _logger.Warning(
                        "ClearTapsiStock: Failed SKU={Sku}, ReferenceCode={ReferenceCode}, Messages={Messages}",
                        item.Sku ?? item.Id ?? string.Empty,
                        item.ReferenceCode ?? string.Empty,
                        string.Join("; ", item.Messages));
                }
            }

            return failed.Count == 0;
        }

        public async Task<bool> ResetAllStockAsync(int targetStock, CancellationToken cancellationToken = default)
        {
            try
            {
                targetStock = Math.Max(0, targetStock);
                var pageSize = Math.Max(1, _settings.TapsiShopGetMethodPageCount);
                var updateBatchSize = Math.Max(1, _apiOptions.BatchSize);
                var runId = Guid.NewGuid().ToString("N");

                _logger.Information("ClearTapsiStock: ResetAllStockAsync starting with target stock {TargetStock}.", targetStock);

                var pageNumber = 1;
                while (!cancellationToken.IsCancellationRequested)
                {
                    _logger.Information("ClearTapsiStock: Fetching product page {PageNumber}.", pageNumber);
                    var pageData = await _tapsiApiClient.GetProductsAsync(pageNumber, pageSize, cancellationToken);
                    if (pageData.Data?.Items == null || pageData.Data.Items.Count == 0 || pageData.Success != true)
                    {
                        _logger.Information("ClearTapsiStock: No products returned for page {PageNumber}; ending pagination.", pageNumber);
                        break;
                    }

                    var resetProducts = BuildProductsForReset(pageData.Data.Items, targetStock, runId);
                    if (resetProducts.Count == 0)
                    {
                        _logger.Information("ClearTapsiStock: Page {PageNumber} contained no valid SKUs.", pageNumber);
                        pageNumber++;
                        continue;
                    }

                    for (var i = 0; i < resetProducts.Count; i += updateBatchSize)
                    {
                        var batch = resetProducts.Skip(i).Take(updateBatchSize).ToList();
                        var tapsiProduct = new TapsiProductViewModel { products = batch };
                        var updateResult = await UpdateProductAsync(tapsiProduct, cancellationToken);
                        _logger.Information(
                            "ClearTapsiStock: PUT completed for page {PageNumber} batch {BatchNumber}. Success={Success}. Products={ProductCount}",
                            pageNumber,
                            i / updateBatchSize + 1,
                            updateResult,
                            batch.Count);

                        if (_apiOptions.DelayBetweenBatchesMs > 0)
                        {
                            await Task.Delay(_apiOptions.DelayBetweenBatchesMs, cancellationToken);
                        }
                    }

                    if (pageData.Data.Items.Count < pageSize)
                    {
                        break;
                    }

                    pageNumber++;
                }

                _logger.Information("ClearTapsiStock: ResetAllStockAsync completed successfully.");
                return true;
            }
            catch (Exception ex)
            {
                _logger.Error(ex, "ClearTapsiStock: ResetAllStockAsync failed.");
                return false;
            }
        }

        public async Task SetCustomProductCountAsync()
        {
            await ResetAllStockAsync(_settings.CustomProductCount);
        }

        private static List<product> BuildProductsForReset(IReadOnlyList<TapsiProductItem> items, int stock, string runId)
        {
            var products = new List<product>();
            foreach (var item in items)
            {
                if (item == null || string.IsNullOrWhiteSpace(item.Sku))
                {
                    continue;
                }

                var sku = item.Sku.Trim();
                if (!Regex.IsMatch(sku, @"^[a-zA-Z0-9]+$"))
                {
                    continue;
                }

                var original = item.OriginalPrice ?? 0m;
                var final = item.FinalPrice ?? 0m;

                products.Add(new product
                {
                    id = sku,
                    stock = stock,
                    price = TapsiPriceNormalizer.ToLongRial(original, TapsiPriceNormalizer.MinimumMultiple),
                    specialprice = TapsiPriceNormalizer.ToLongRial(final, TapsiPriceNormalizer.MinimumMultiple),
                    referenceCode = $"{runId}:{sku}:reset"
                });
            }

            return products;
        }
    }
}
