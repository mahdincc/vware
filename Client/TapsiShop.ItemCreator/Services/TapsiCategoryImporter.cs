using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using TapsiShop.ItemCreator.Models;

namespace TapsiShop.ItemCreator.Services
{
    public interface ITapsiCategoryImporter
    {
        Task<TapsiCategoryImportResult> ImportAsync(TapsiCategoryImportRequest request, CancellationToken cancellationToken = default);
    }

    public sealed class TapsiCategoryImporter : ITapsiCategoryImporter
    {
        private readonly ITapsiShopSearchClient _searchClient;
        private readonly SimpleProductItemPreparer _preparer;
        private readonly TapsiShopOptions _options;
        private readonly ILogger<TapsiCategoryImporter> _logger;

        public TapsiCategoryImporter(
            ITapsiShopSearchClient searchClient,
            SimpleProductItemPreparer preparer,
            IOptions<TapsiShopOptions> options,
            ILogger<TapsiCategoryImporter> logger)
        {
            _searchClient = searchClient ?? throw new ArgumentNullException(nameof(searchClient));
            _preparer = preparer ?? throw new ArgumentNullException(nameof(preparer));
            _options = options?.Value ?? throw new ArgumentNullException(nameof(options));
            _logger = logger ?? throw new ArgumentNullException(nameof(logger));
        }

        public async Task<TapsiCategoryImportResult> ImportAsync(
            TapsiCategoryImportRequest request,
            CancellationToken cancellationToken = default)
        {
            if (request == null)
            {
                throw new ArgumentNullException(nameof(request));
            }

            var items = new List<TapsiCreateSourceItem>();
            var failures = new List<string>();

            if (string.IsNullOrWhiteSpace(request.CategoryUrl))
            {
                failures.Add("Category URL is required.");
                return new TapsiCategoryImportResult
                {
                    Items = items,
                    Failures = failures
                };
            }

            if (!Uri.TryCreate(request.CategoryUrl, UriKind.Absolute, out var uri))
            {
                var message = "Category URL must be a valid absolute URI.";
                _logger.LogWarning(message);
                failures.Add(message);
                return new TapsiCategoryImportResult
                {
                    Items = items,
                    Failures = failures
                };
            }

            var filters = SearchUrlHelper.ParseQueryParameters(uri.Query);
            var categoryIds = SearchUrlHelper.ExtractDelimitedIds(filters.TryGetValue("categories", out var categories) ? categories : null, trimHierarchySuffix: true);

            if (categoryIds.Count == 0)
            {
                const string message = "Category URL did not contain any valid category IDs.";
                _logger.LogWarning(message + " URL: {Url}", request.CategoryUrl);
                failures.Add(message);
                return new TapsiCategoryImportResult
                {
                    Items = items,
                    Failures = failures
                };
            }

            var brandIds = SearchUrlHelper.ExtractDelimitedIds(filters.TryGetValue("brands", out var brands) ? brands : null, trimHierarchySuffix: false);
            var term = SearchUrlHelper.DetermineTerm(filters);

            var pageSize = Math.Max(_options.SearchPageSize, 1);
            var maxPages = Math.Max(_options.MaxSearchPages, 1);

            _logger.LogInformation(
                "Importing category URL {Url}. Categories={Categories}. Brands={Brands}. Term=\"{Term}\". PageSize={PageSize}, MaxPages={MaxPages}.",
                request.CategoryUrl,
                string.Join(",", categoryIds),
                brandIds.Count == 0 ? "(none)" : string.Join(",", brandIds),
                term ?? string.Empty,
                pageSize,
                maxPages);

            var seenIds = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            var fixedPriceOverride = ConvertFixedPriceOverride(request.FixedPriceOverride);

            TapsiShopSearchRequest BuildSearchRequest(int page) => new()
            {
                CategoryIds = new List<string>(categoryIds),
                BrandIds = new List<string>(brandIds),
                Term = term ?? string.Empty,
                FinalExpressDeterminations = new List<string>(),
                AttributeFilters = new List<object>(),
                CollectionId = null,
                StoreId = null,
                CanDeliverInPerson = false,
                IsPurchaseCouponOnly = false,
                PageSize = pageSize,
                PageNumber = page,
                SearchOption = 3,
                OriginalSearchUrl = request.CategoryUrl
            };

            for (var pageNumber = 1; pageNumber <= maxPages; pageNumber++)
            {
                cancellationToken.ThrowIfCancellationRequested();

                var searchRequest = BuildSearchRequest(pageNumber);
                IReadOnlyList<TapsiShopSearchProduct> products;
                try
                {
                    products = await _searchClient.SearchAsync(searchRequest, cancellationToken);
                }
                catch (Exception ex)
                {
                    var message = $"SearchView call failed on page {pageNumber}: {ex.Message}";
                    _logger.LogWarning(ex, message);
                    failures.Add(message);
                    break;
                }

                if (products.Count == 0)
                {
                    _logger.LogInformation("SearchView returned no products on page {Page}. Stopping pagination.", pageNumber);
                    break;
                }

                _logger.LogInformation(
                    "SearchView page {Page} returned {Count} product(s).",
                    pageNumber,
                    products.Count);

                foreach (var product in products)
                {
                    var simpleProductId = product.SimpleProductId?.Trim();
                    if (string.IsNullOrWhiteSpace(simpleProductId))
                    {
                        failures.Add($"Page {pageNumber}: Search result missing SimpleProductId.");
                        continue;
                    }

                    if (!seenIds.Add(simpleProductId))
                    {
                        _logger.LogDebug("Skipping duplicate SimpleProductId={SimpleProductId}.", simpleProductId);
                        continue;
                    }

                    try
                    {
                        var prepared = await _preparer.PrepareItemFromSimpleProductAsync(
                            simpleProductId,
                            fixedPriceOverride,
                            _logger,
                            cancellationToken);
                        items.Add(prepared.Item);
                    }
                    catch (Exception ex)
                    {
                        var message = $"Page {pageNumber}: Failed to prepare SimpleProductId={simpleProductId}.";
                        _logger.LogWarning(ex, message);
                        failures.Add($"{message} Reason: {ex.Message}");
                    }
                }

                if (products.Count < pageSize)
                {
                    _logger.LogInformation("Received fewer than PageSize products ({Count} < {PageSize}). Ending pagination loop.", products.Count, pageSize);
                    break;
                }
            }

            _logger.LogInformation(
                "Category import completed. Products discovered: {DiscoveredCount}. Prepared items: {PreparedCount}. Failures: {FailureCount}.",
                seenIds.Count,
                items.Count,
                failures.Count);

            return new TapsiCategoryImportResult
            {
                Items = items,
                Failures = failures
            };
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

    public sealed class TapsiCategoryImportRequest
    {
        public string CategoryUrl { get; set; } = default!;

        public decimal? FixedPriceOverride { get; set; }
    }

    public sealed class TapsiCategoryImportResult
    {
        public IReadOnlyList<TapsiCreateSourceItem> Items { get; init; } = Array.Empty<TapsiCreateSourceItem>();

        public IReadOnlyList<string> Failures { get; init; } = Array.Empty<string>();
    }
}
