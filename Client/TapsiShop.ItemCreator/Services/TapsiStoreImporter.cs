using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using TapsiShop.ItemCreator.Models;

namespace TapsiShop.ItemCreator.Services
{
    public interface ITapsiStoreImporter
    {
        Task<TapsiCategoryImportResult> ImportFromStoreUrlAsync(
            string storeUrl,
            decimal? fixedPriceOverride,
            string? categoryFilterId,
            CancellationToken cancellationToken = default);
    }

    public sealed class TapsiStoreImporter : ITapsiStoreImporter
    {
        private readonly ITapsiStoreProductClient _productClient;
        private readonly SimpleProductItemPreparer _preparer;
        private readonly TapsiTapsiApiClient _tapsiApiClient;
        private readonly TapsiShopOptions _options;
        private readonly ILogger<TapsiStoreImporter> _logger;

        public TapsiStoreImporter(
            ITapsiStoreProductClient productClient,
            SimpleProductItemPreparer preparer,
            TapsiTapsiApiClient tapsiApiClient,
            IOptions<TapsiShopOptions> options,
            ILogger<TapsiStoreImporter> logger)
        {
            _productClient = productClient ?? throw new ArgumentNullException(nameof(productClient));
            _preparer = preparer ?? throw new ArgumentNullException(nameof(preparer));
            _tapsiApiClient = tapsiApiClient ?? throw new ArgumentNullException(nameof(tapsiApiClient));
            _options = options?.Value ?? throw new ArgumentNullException(nameof(options));
            _logger = logger ?? throw new ArgumentNullException(nameof(logger));
        }

        public async Task<TapsiCategoryImportResult> ImportFromStoreUrlAsync(
            string storeUrl,
            decimal? fixedPriceOverride,
            string? categoryFilterId,
            CancellationToken cancellationToken = default)
        {
            var items = new List<TapsiCreateSourceItem>();
            var failures = new List<string>();

            if (string.IsNullOrWhiteSpace(storeUrl))
            {
                failures.Add("Store URL is required.");
                return new TapsiCategoryImportResult
                {
                    Items = items,
                    Failures = failures
                };
            }

            if (!Uri.TryCreate(storeUrl, UriKind.Absolute, out var uri))
            {
                const string message = "Store URL must be a valid absolute URI.";
                _logger.LogWarning("{Message} URL: {Url}", message, storeUrl);
                failures.Add(message);
                return new TapsiCategoryImportResult
                {
                    Items = items,
                    Failures = failures
                };
            }

            var storeId = ExtractStoreIdFromUri(uri);
            if (string.IsNullOrWhiteSpace(storeId))
            {
                const string message = "Store URL did not contain a valid store ID.";
                _logger.LogWarning("{Message} URL: {Url}", message, storeUrl);
                failures.Add(message);
                return new TapsiCategoryImportResult
                {
                    Items = items,
                    Failures = failures
                };
            }

            var pageSize = Math.Max(_options.StorePageSize, 1);
            var maxPages = Math.Max(_options.MaxStorePages, 1);
            var categoryFilter = string.IsNullOrWhiteSpace(categoryFilterId) ? null : categoryFilterId.Trim();
            var seenHsins = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            var fixedPrice = ConvertFixedPriceOverride(fixedPriceOverride);
            const int MaxDetailedFailureLogs = 20;
            var detailedFailureLogCount = 0;

            _logger.LogInformation(
                "Importing store URL {Url}. StoreId={StoreId}. CategoryFilter={CategoryFilter}. PageSize={PageSize}, MaxPages={MaxPages}.",
                storeUrl,
                storeId,
                categoryFilter ?? "(none)",
                pageSize,
                maxPages);

            for (var pageNumber = 1; pageNumber <= maxPages; pageNumber++)
            {
                cancellationToken.ThrowIfCancellationRequested();

                TapsiStoreProductsPage? page;
                try
                {
                    page = await _productClient.GetProductsPageAsync(storeId, pageNumber, pageSize, cancellationToken);
                }
                catch (Exception ex)
                {
                    var message = $"Failed to fetch store page {pageNumber}.";
                    _logger.LogWarning(ex, message + " StoreId={StoreId}", storeId);
                    failures.Add($"{message} Reason: {ex.Message}");
                    break;
                }

                if (page == null || page.Items.Count == 0)
                {
                    _logger.LogInformation("Store page {PageNumber} returned no products. Ending pagination.", pageNumber);
                    break;
                }

                _logger.LogInformation(
                    "Store page {PageNumber} returned {Count} product(s) (totalItems={TotalItems}).",
                    pageNumber,
                    page.Items.Count,
                    page.TotalItems);

                foreach (var product in page.Items)
                {
                    if (product.Availability == false
                        || (product.Inventory ?? 0) <= 0
                        || product.FinalPrice == null
                        || product.FinalPrice <= 0)
                    {
                        _logger.LogTrace(
                            "Skipping HSIN={Hsin} due to availability/inventory/price filters. Availability={Availability}, Inventory={Inventory}, FinalPrice={FinalPrice}.",
                            product.Hsin,
                            product.Availability,
                            product.Inventory,
                            product.FinalPrice);

                        continue;
                    }

                    var hsin = product.Hsin?.Trim();
                    if (string.IsNullOrWhiteSpace(hsin))
                    {
                        failures.Add($"Page {pageNumber}: Product '{product.Name ?? product.Id ?? "(unknown)"}' missing HSIN.");
                        continue;
                    }

                    if (!seenHsins.Add(hsin))
                    {
                        _logger.LogDebug("Skipping duplicate HSIN={Hsin}.", hsin);
                        continue;
                    }

                    if (categoryFilter != null &&
                        !string.Equals(product.Category?.Id, categoryFilter, StringComparison.OrdinalIgnoreCase))
                    {
                        _logger.LogDebug("Skipping HSIN={Hsin} due to category filter {CategoryFilter}.", hsin, categoryFilter);
                        continue;
                    }

                    var detailResult = await _tapsiApiClient.GetProductDetailAsync(hsin, storeId, cancellationToken);
                    if (!detailResult.IsSuccess)
                    {
                        var message = $"Page {pageNumber}: Failed to fetch product detail for HSIN={hsin}. Reason: {detailResult.Error}";
                        _logger.LogWarning(message);
                        failures.Add(message);
                        continue;
                    }

                    var sourceSimpleProductId = detailResult.SourceSimpleProductId ?? hsin;

                    try
                    {
                        _logger.LogInformation(
                            "[BulkImport] Preparing HSIN={Hsin} via single-link pipeline (SimpleProductId={SimpleProductId}).",
                            hsin,
                            sourceSimpleProductId);

                        var prepared = await _preparer.PrepareItemFromSimpleProductAsync(
                            sourceSimpleProductId,
                            fixedPrice,
                            _logger,
                            cancellationToken);
                        items.Add(prepared.Item);
                    }
                    catch (Exception ex)
                    {
                        var failureMessage = $"Page {pageNumber}: Failed to prepare HSIN={hsin}.";
                        var failureDetail = $"{failureMessage} Reason: {ex.Message}";
                        failures.Add(failureDetail);

                        if (detailedFailureLogCount < MaxDetailedFailureLogs)
                        {
                            _logger.LogWarning(ex, "[BulkImport] FAILED HSIN={Hsin}: {Message}", hsin, failureDetail);
                        }
                        else if (detailedFailureLogCount == MaxDetailedFailureLogs)
                        {
                            _logger.LogWarning("More failures occurred; suppressing further per-item failure logs.");
                        }

                        detailedFailureLogCount++;
                    }
                }

                if (page.Items.Count < pageSize)
                {
                    _logger.LogInformation("Received fewer than page size products ({Count} < {PageSize}). Ending pagination.", page.Items.Count, pageSize);
                    break;
                }
            }

            _logger.LogInformation(
                "Store import completed. StoreId={StoreId}. Products discovered: {DiscoveredCount}. Prepared items: {PreparedCount}. Failures: {FailureCount}.",
                storeId,
                seenHsins.Count,
                items.Count,
                failures.Count);

            return new TapsiCategoryImportResult
            {
                Items = items,
                Failures = failures
            };
        }

        private static string? ExtractStoreIdFromUri(Uri uri)
        {
            var segments = uri.AbsolutePath
                .Split('/', StringSplitOptions.RemoveEmptyEntries)
                .Select(segment => segment.Trim())
                .Where(segment => !string.IsNullOrEmpty(segment))
                .ToArray();

            var storeSegmentIndex = Array.FindIndex(segments, segment => segment.Equals("store", StringComparison.OrdinalIgnoreCase));
            if (storeSegmentIndex >= 0)
            {
                for (var i = storeSegmentIndex + 1; i < segments.Length; i++)
                {
                    var candidate = segments[i];
                    if (long.TryParse(candidate, out _))
                    {
                        return candidate;
                    }
                }
            }

            var query = uri.Query;
            if (!string.IsNullOrWhiteSpace(query))
            {
                var pair = ExtractQueryValue(query, "storeId") ?? ExtractQueryValue(query, "store_id");
                if (!string.IsNullOrWhiteSpace(pair) && long.TryParse(pair, out _))
                {
                    return pair;
                }
            }

            return null;
        }

        private static string? ExtractQueryValue(string query, string key)
        {
            if (string.IsNullOrWhiteSpace(query))
            {
                return null;
            }

            var trimmed = query.TrimStart('?');
            foreach (var token in trimmed.Split('&', StringSplitOptions.RemoveEmptyEntries))
            {
                var parts = token.Split('=', 2, StringSplitOptions.None);
                if (parts.Length != 2)
                {
                    continue;
                }

                if (parts[0].Equals(key, StringComparison.OrdinalIgnoreCase))
                {
                    return Uri.UnescapeDataString(parts[1]);
                }
            }

            return null;
        }

        private static long? ConvertFixedPriceOverride(decimal? value)
        {
            if (!value.HasValue)
            {
                return null;
            }

            var rounded = Math.Round(value.Value, MidpointRounding.AwayFromZero);
            return Convert.ToInt64(rounded);
        }
    }
}
