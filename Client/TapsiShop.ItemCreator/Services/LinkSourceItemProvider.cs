using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Extensions.Logging;
using TapsiShop.ItemCreator.Models;

namespace TapsiShop.ItemCreator.Services
{
    public class LinkSourceItemProvider
    {
        private readonly ILogger<LinkSourceItemProvider> _logger;
        private readonly TapsiTapsiApiClient _apiClient;

        private static readonly JsonSerializerOptions SerializerOptions = new JsonSerializerOptions
        {
            PropertyNameCaseInsensitive = true
        };

        public LinkSourceItemProvider(
            ILogger<LinkSourceItemProvider> logger,
            TapsiTapsiApiClient apiClient)
        {
            _logger = logger;
            _apiClient = apiClient;
        }

        public async Task<LinkSourceItemProviderResult> GetItemsFromLinksAsync(IEnumerable<string> links, CancellationToken cancellationToken = default)
        {
            var results = new LinkSourceItemProviderResult();

            foreach (var link in links.Where(l => !string.IsNullOrWhiteSpace(l)))
            {
                _logger.LogInformation("Parsing link: {Link}", link);

                if (!Uri.TryCreate(link, UriKind.Absolute, out var uri))
                {
                    _logger.LogWarning("Invalid or unsupported link format: {Link}", link);
                    continue;
                }

                var queryParams = ParseQuery(uri.Query);

                if (IsVendorSellLink(uri))
                {
                    _logger.LogInformation("Detected vendor sell link.");
                    var added = TryAddVendorProducts(queryParams, results.Items);
                    _logger.LogInformation("Parsed {Count} product(s) from link.", added);
                    continue;
                }

                if (IsCustomerProductLink(uri, queryParams, out var hsin, out var storeId))
                {
                    _logger.LogInformation("Detected tapsi product link. HSIN={Hsin}, StoreId={StoreId}.", hsin, storeId);
                    var detail = await _apiClient.GetProductDetailAsync(hsin, storeId, cancellationToken);
                    if (!detail.IsSuccess)
                    {
                        var reason = string.IsNullOrWhiteSpace(detail.Error) ? "unable to fetch product detail" : detail.Error;
                        if (detail.IsGuestTokenMissing)
                        {
                            _logger.LogWarning("Skipping product HSIN={Hsin}, StoreId={StoreId} because guest token is missing and product detail cannot be fetched.", hsin, storeId);
                        }
                        else
                        {
                            _logger.LogWarning("Skipping product HSIN={Hsin}, StoreId={StoreId} because product detail could not be fetched: {Reason}", hsin, storeId, reason);
                        }

                        results.ProductDetailFailures.Add(new ProductDetailFailure
                        {
                            Hsin = hsin,
                            StoreId = storeId,
                            Reason = reason,
                            IsNetworkFailure = detail.IsNetworkFailure,
                            IsGuestTokenMissing = detail.IsGuestTokenMissing
                        });
                        continue;
                    }

                    if (string.IsNullOrWhiteSpace(detail.SourceSimpleProductId))
                    {
                        _logger.LogWarning("Skipping link (no valid products found): {Link}. Reason: missing product id.", link);
                        continue;
                    }

                    var basePrice = detail.BaseFinalPrice ?? 0;
                    var basePriceLong = ConvertToLong(basePrice);
                    if (basePriceLong <= 0)
                    {
                        _logger.LogWarning("Skipping link (no valid products found): {Link}. Reason: invalid price {Price}.", link, basePrice);
                        continue;
                    }

                    results.Items.Add(new TapsiCreateSourceItem
                    {
                        SourceSimpleProductId = detail.SourceSimpleProductId,
                        BaseFinalPrice = basePriceLong
                    });

                    _logger.LogInformation("Added item from product detail. SourceId: {SourceId}, BasePriceToman: {BasePrice}", detail.SourceSimpleProductId, basePriceLong);
                    continue;
                }

                _logger.LogWarning("Invalid or unsupported link format: {Link}", link);
            }

            return results;
        }

        private static bool IsVendorSellLink(Uri uri)
        {
            return string.Equals(uri.Host, "vendor.tapsi.shop", StringComparison.OrdinalIgnoreCase)
                   && uri.AbsolutePath.StartsWith("/products/sell", StringComparison.OrdinalIgnoreCase);
        }

        private int TryAddVendorProducts(Dictionary<string, string> queryParams, List<TapsiCreateSourceItem> results)
        {
            if (!queryParams.TryGetValue("products", out var productsParam) || string.IsNullOrWhiteSpace(productsParam))
            {
                _logger.LogWarning("Skipping vendor link (no valid products found). Reason: products query param missing.");
                return 0;
            }

            var decodedProducts = Uri.UnescapeDataString(productsParam);

            List<LinkProduct>? products;
            try
            {
                products = JsonSerializer.Deserialize<List<LinkProduct>>(decodedProducts, SerializerOptions);
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "Skipping vendor link. Reason: Invalid products JSON.");
                return 0;
            }

            if (products == null || products.Count == 0)
            {
                _logger.LogWarning("Skipping vendor link (no valid products found). Reason: empty products array.");
                return 0;
            }

            var addedCount = 0;
            foreach (var product in products)
            {
                if (string.IsNullOrWhiteSpace(product.Id) || product.FinalPrice == null)
                {
                    continue;
                }

                var basePrice = ConvertToLong(product.FinalPrice.Value);
                results.Add(new TapsiCreateSourceItem
                {
                    SourceSimpleProductId = product.Id!,
                    BaseFinalPrice = basePrice
                });
                addedCount++;
            }

            return addedCount;
        }

        private bool IsCustomerProductLink(Uri uri, Dictionary<string, string> queryParams, out string hsin, out string storeId)
        {
            hsin = string.Empty;
            storeId = string.Empty;

            if (!string.Equals(uri.Host, "tapsi.shop", StringComparison.OrdinalIgnoreCase))
            {
                return false;
            }

            var segments = uri.AbsolutePath.Split('/', StringSplitOptions.RemoveEmptyEntries);
            if (segments.Length < 2 || !segments[0].Equals("product", StringComparison.OrdinalIgnoreCase))
            {
                return false;
            }

            hsin = segments[1];
            queryParams.TryGetValue("store_id", out var storeIdValue);
            storeId = storeIdValue ?? string.Empty;

            if (string.IsNullOrWhiteSpace(hsin) || string.IsNullOrWhiteSpace(storeId))
            {
                _logger.LogWarning("Skipping link (no valid products found): {Link}. Reason: missing HSIN or store_id.", uri.ToString());
                return false;
            }

            return true;
        }

        private static Dictionary<string, string> ParseQuery(string query)
        {
            var result = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

            if (string.IsNullOrWhiteSpace(query))
            {
                return result;
            }

            var trimmed = query.TrimStart('?');
            var pairs = trimmed.Split('&', StringSplitOptions.RemoveEmptyEntries);

            foreach (var pair in pairs)
            {
                var parts = pair.Split('=', 2, StringSplitOptions.None);
                if (parts.Length == 0 || string.IsNullOrWhiteSpace(parts[0]))
                {
                    continue;
                }

                var key = Uri.UnescapeDataString(parts[0]);
                var value = parts.Length > 1 ? Uri.UnescapeDataString(parts[1]) : string.Empty;
                result[key] = value;
            }

            return result;
        }

        private static long ConvertToLong(decimal value) => (long)Math.Round(value, MidpointRounding.AwayFromZero);

        private sealed class LinkProduct
        {
            public string? Id { get; set; }
            public decimal? FinalPrice { get; set; }
        }
    }
}
