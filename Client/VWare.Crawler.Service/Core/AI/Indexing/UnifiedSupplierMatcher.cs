using Domains.Enums;
using VWare.Crawler.Service.Core.AI.Indexing.FeaturePacks;
using FeaturePackMatchConfidence = VWare.Crawler.Service.Core.AI.Indexing.FeaturePacks.MatchConfidence;

namespace VWare.Crawler.Service.Core.AI.Indexing;

/// <summary>
/// Result of matching a source product to supplier products.
/// </summary>
public class UnifiedMatchResult
{
    /// <summary>Source product URL (SnappShop or Digikala).</summary>
    public string SourceUrl { get; set; } = string.Empty;

    /// <summary>Source product title.</summary>
    public string SourceTitle { get; set; } = string.Empty;

    /// <summary>Source category code.</summary>
    public string SourceCategory { get; set; } = string.Empty;

    /// <summary>Source type (SnappShop or Digikala).</summary>
    public string SourceType { get; set; } = string.Empty;

    /// <summary>Matched supplier product.</summary>
    public SupplierProduct? MatchedSupplier { get; set; }

    /// <summary>Match score (0-100).</summary>
    public int Score { get; set; }

    /// <summary>Match confidence level.</summary>
    public FeaturePackMatchConfidence Confidence { get; set; } = FeaturePackMatchConfidence.None;

    /// <summary>Reason if no match found.</summary>
    public string? NoMatchReason { get; set; }

    /// <summary>Top candidate matches (for debugging).</summary>
    public List<(SupplierProduct Product, MatchResult Match)> TopCandidates { get; set; } = new();

    /// <summary>Has a confident match (score >= 80).</summary>
    public bool IsConfidentMatch => Score >= 80 && Confidence == FeaturePackMatchConfidence.High;

    /// <summary>Has a probable match (score >= 60).</summary>
    public bool IsProbableMatch => Score >= 60 && Confidence >= FeaturePackMatchConfidence.Medium;
}

// Note: Uses MatchConfidence from FeaturePacks.ProductMatcher

/// <summary>
/// Batch result for matching multiple products.
/// </summary>
public class UnifiedMatchBatchResult
{
    /// <summary>Source type (SnappShop or Digikala).</summary>
    public string SourceType { get; set; } = string.Empty;

    /// <summary>Target supplier name.</summary>
    public string SupplierName { get; set; } = string.Empty;

    /// <summary>Category code.</summary>
    public string CategoryCode { get; set; } = string.Empty;

    /// <summary>Total products processed.</summary>
    public int TotalProducts { get; set; }

    /// <summary>Number of confident matches.</summary>
    public int ConfidentMatches { get; set; }

    /// <summary>Number of probable matches.</summary>
    public int ProbableMatches { get; set; }

    /// <summary>Number of products with no match.</summary>
    public int NoMatches { get; set; }

    /// <summary>Number of errors during matching.</summary>
    public int Errors { get; set; }

    /// <summary>All match results.</summary>
    public List<UnifiedMatchResult> Results { get; set; } = new();

    /// <summary>Confident match rate percentage.</summary>
    public double ConfidentMatchRate => TotalProducts > 0 ? ConfidentMatches * 100.0 / TotalProducts : 0;

    /// <summary>Probable match rate percentage.</summary>
    public double ProbableMatchRate => TotalProducts > 0 ? (ConfidentMatches + ProbableMatches) * 100.0 / TotalProducts : 0;

    /// <summary>No match rate percentage.</summary>
    public double NoMatchRate => TotalProducts > 0 ? NoMatches * 100.0 / TotalProducts : 0;
}

/// <summary>
/// Unified matcher that supports bidirectional matching:
/// - SnappShop products -> Supplier products
/// - Digikala products -> Supplier products
/// </summary>
public class UnifiedSupplierMatcher
{
    private readonly Dictionary<string, ProductMatcher> _matchersByCategory;
    private readonly SupplierIndexCollection _supplierIndex;

    public UnifiedSupplierMatcher(SupplierIndexCollection supplierIndex)
    {
        _supplierIndex = supplierIndex;
        _matchersByCategory = new Dictionary<string, ProductMatcher>(StringComparer.OrdinalIgnoreCase);

        // Build a ProductMatcher for each category from supplier products
        foreach (var (categoryCode, index) in supplierIndex.Indexes)
        {
            var featurePacks = index.GetMatchableProducts()
                .Where(p => FeaturePackFactory.IsSupported(p.CategoryCode))
                .Select(p =>
                {
                    try
                    {
                        var pack = FeaturePackFactory.FromSupplierProduct(p);
                        return pack;
                    }
                    catch
                    {
                        return null;
                    }
                })
                .Where(p => p != null)
                .Cast<BaseFeaturePack>()
                .ToList();

            if (featurePacks.Count > 0)
            {
                _matchersByCategory[categoryCode] = new ProductMatcher(featurePacks);
            }
        }
    }

    /// <summary>
    /// Gets the supplier name.
    /// </summary>
    public string SupplierName => _supplierIndex.SupplierName;

    /// <summary>
    /// Gets available categories.
    /// </summary>
    public IReadOnlyCollection<string> AvailableCategories => _matchersByCategory.Keys.ToList();

    #region SnappShop -> Supplier Matching

    /// <summary>
    /// Matches a SnappShop product to supplier products.
    /// </summary>
    public UnifiedMatchResult MatchSnappShopToSupplier(SnappShopReferenceProduct snappShopProduct)
    {
        var result = new UnifiedMatchResult
        {
            SourceUrl = snappShopProduct.Url,
            SourceTitle = snappShopProduct.TitleFa,
            SourceCategory = snappShopProduct.CategoryCode,
            SourceType = "SnappShop"
        };

        if (!FeaturePackFactory.IsSupported(snappShopProduct.CategoryCode))
        {
            result.NoMatchReason = $"Unsupported category: {snappShopProduct.CategoryCode}";
            return result;
        }

        if (!_matchersByCategory.TryGetValue(snappShopProduct.CategoryCode, out var matcher))
        {
            result.NoMatchReason = $"No supplier products in category: {snappShopProduct.CategoryCode}";
            return result;
        }

        try
        {
            var featurePack = FeaturePackFactory.FromSnappShopProduct(snappShopProduct);
            var matches = matcher.FindAllMatches(featurePack, 5);

            if (matches.Count == 0)
            {
                result.NoMatchReason = "No candidates found";
                return result;
            }

            var bestMatch = matches[0];
            result.Score = bestMatch.Score;
            result.Confidence = DetermineConfidence(bestMatch);

            if (result.Confidence >= FeaturePackMatchConfidence.Medium)
            {
                // Find the supplier product by URL
                var supplierIndex = _supplierIndex.Indexes[snappShopProduct.CategoryCode];
                result.MatchedSupplier = supplierIndex.GetByUrl(bestMatch.MatchedProduct?.Url ?? string.Empty);
            }

            // Store top candidates for debugging
            foreach (var match in matches.Take(3))
            {
                var supplierProduct = _supplierIndex.Indexes[snappShopProduct.CategoryCode].GetByUrl(match.MatchedProduct?.Url ?? string.Empty);
                if (supplierProduct != null)
                {
                    result.TopCandidates.Add((supplierProduct, match));
                }
            }

            if (result.Confidence == FeaturePackMatchConfidence.None)
            {
                result.NoMatchReason = bestMatch.HardRejectReasons.Count > 0 ? bestMatch.HardRejectReasons.First() : "Score too low";
            }
        }
        catch (Exception ex)
        {
            result.NoMatchReason = $"Matching error: {ex.Message}";
        }

        return result;
    }

    /// <summary>
    /// Matches multiple SnappShop products to supplier products.
    /// </summary>
    public UnifiedMatchBatchResult MatchSnappShopBatchToSupplier(
        IEnumerable<SnappShopReferenceProduct> snappShopProducts,
        string? categoryFilter = null,
        int? maxProducts = null)
    {
        var batch = new UnifiedMatchBatchResult
        {
            SourceType = "SnappShop",
            SupplierName = _supplierIndex.SupplierName,
            CategoryCode = categoryFilter ?? "All"
        };

        var products = snappShopProducts.AsEnumerable();
        if (!string.IsNullOrEmpty(categoryFilter))
        {
            products = products.Where(p => p.CategoryCode.Equals(categoryFilter, StringComparison.OrdinalIgnoreCase));
        }
        if (maxProducts.HasValue)
        {
            products = products.Take(maxProducts.Value);
        }

        foreach (var product in products)
        {
            batch.TotalProducts++;

            try
            {
                var result = MatchSnappShopToSupplier(product);
                batch.Results.Add(result);

                if (result.IsConfidentMatch)
                    batch.ConfidentMatches++;
                else if (result.IsProbableMatch)
                    batch.ProbableMatches++;
                else
                    batch.NoMatches++;
            }
            catch
            {
                batch.Errors++;
            }
        }

        return batch;
    }

    /// <summary>
    /// Matches all SnappShop indexes to supplier products.
    /// </summary>
    public List<UnifiedMatchBatchResult> MatchSnappShopIndexesToSupplier(
        IEnumerable<SnappShopReferenceIndex> snappShopIndexes,
        int? maxPerCategory = null)
    {
        var results = new List<UnifiedMatchBatchResult>();

        foreach (var index in snappShopIndexes)
        {
            var products = index.GetMatchableProducts();
            var batch = MatchSnappShopBatchToSupplier(products, index.CategoryCode, maxPerCategory);
            results.Add(batch);
        }

        return results;
    }

    #endregion

    #region Digikala -> Supplier Matching

    /// <summary>
    /// Matches a Digikala product to supplier products.
    /// </summary>
    public UnifiedMatchResult MatchDigikalaToSupplier(DigikalaReferenceProduct digikalaProduct)
    {
        var result = new UnifiedMatchResult
        {
            SourceUrl = digikalaProduct.Url,
            SourceTitle = digikalaProduct.TitleFa,
            SourceCategory = digikalaProduct.CategoryCode,
            SourceType = "Digikala"
        };

        if (!FeaturePackFactory.IsSupported(digikalaProduct.CategoryCode))
        {
            result.NoMatchReason = $"Unsupported category: {digikalaProduct.CategoryCode}";
            return result;
        }

        if (!_matchersByCategory.TryGetValue(digikalaProduct.CategoryCode, out var matcher))
        {
            result.NoMatchReason = $"No supplier products in category: {digikalaProduct.CategoryCode}";
            return result;
        }

        try
        {
            var featurePack = FeaturePackFactory.FromDigikalaProduct(digikalaProduct);
            var matches = matcher.FindAllMatches(featurePack, 5);

            if (matches.Count == 0)
            {
                result.NoMatchReason = "No candidates found";
                return result;
            }

            var bestMatch = matches[0];
            result.Score = bestMatch.Score;
            result.Confidence = DetermineConfidence(bestMatch);

            if (result.Confidence >= FeaturePackMatchConfidence.Medium)
            {
                // Find the supplier product by URL
                var supplierIndex = _supplierIndex.Indexes[digikalaProduct.CategoryCode];
                result.MatchedSupplier = supplierIndex.GetByUrl(bestMatch.MatchedProduct?.Url ?? string.Empty);
            }

            // Store top candidates for debugging
            foreach (var match in matches.Take(3))
            {
                var supplierProduct = _supplierIndex.Indexes[digikalaProduct.CategoryCode].GetByUrl(match.MatchedProduct?.Url ?? string.Empty);
                if (supplierProduct != null)
                {
                    result.TopCandidates.Add((supplierProduct, match));
                }
            }

            if (result.Confidence == FeaturePackMatchConfidence.None)
            {
                result.NoMatchReason = bestMatch.HardRejectReasons.Count > 0 ? bestMatch.HardRejectReasons.First() : "Score too low";
            }
        }
        catch (Exception ex)
        {
            result.NoMatchReason = $"Matching error: {ex.Message}";
        }

        return result;
    }

    /// <summary>
    /// Matches multiple Digikala products to supplier products.
    /// </summary>
    public UnifiedMatchBatchResult MatchDigikalaBatchToSupplier(
        IEnumerable<DigikalaReferenceProduct> digikalaProducts,
        string? categoryFilter = null,
        int? maxProducts = null)
    {
        var batch = new UnifiedMatchBatchResult
        {
            SourceType = "Digikala",
            SupplierName = _supplierIndex.SupplierName,
            CategoryCode = categoryFilter ?? "All"
        };

        var products = digikalaProducts.AsEnumerable();
        if (!string.IsNullOrEmpty(categoryFilter))
        {
            products = products.Where(p => p.CategoryCode.Equals(categoryFilter, StringComparison.OrdinalIgnoreCase));
        }
        if (maxProducts.HasValue)
        {
            products = products.Take(maxProducts.Value);
        }

        foreach (var product in products)
        {
            batch.TotalProducts++;

            try
            {
                var result = MatchDigikalaToSupplier(product);
                batch.Results.Add(result);

                if (result.IsConfidentMatch)
                    batch.ConfidentMatches++;
                else if (result.IsProbableMatch)
                    batch.ProbableMatches++;
                else
                    batch.NoMatches++;
            }
            catch
            {
                batch.Errors++;
            }
        }

        return batch;
    }

    /// <summary>
    /// Matches all Digikala indexes to supplier products.
    /// </summary>
    public List<UnifiedMatchBatchResult> MatchDigikalaIndexesToSupplier(
        IEnumerable<DigikalaReferenceIndex> digikalaIndexes,
        int? maxPerCategory = null)
    {
        var results = new List<UnifiedMatchBatchResult>();

        foreach (var index in digikalaIndexes)
        {
            var products = index.Products
                .Where(p => p.CategoryConfidence >= CategoryConfidence.Medium);
            var batch = MatchDigikalaBatchToSupplier(products, index.Category, maxPerCategory);
            results.Add(batch);
        }

        return results;
    }

    #endregion

    #region Helper Methods

    private static FeaturePackMatchConfidence DetermineConfidence(MatchResult match)
    {
        if (match.IsConfidentMatch)
            return FeaturePackMatchConfidence.High;
        if (match.IsProbableMatch)
            return FeaturePackMatchConfidence.Medium;
        if (match.Score >= 40)
            return FeaturePackMatchConfidence.Low;
        return FeaturePackMatchConfidence.None;
    }

    #endregion
}

/// <summary>
/// Builder for creating UnifiedSupplierMatcher from various sources.
/// </summary>
public static class UnifiedSupplierMatcherBuilder
{
    /// <summary>
    /// Creates a matcher from a pre-loaded supplier index collection.
    /// </summary>
    public static UnifiedSupplierMatcher FromCollection(SupplierIndexCollection collection)
    {
        return new UnifiedSupplierMatcher(collection);
    }

    /// <summary>
    /// Creates a matcher by loading indexes from a directory.
    /// </summary>
    public static async Task<UnifiedSupplierMatcher> FromDirectoryAsync(string directoryPath, string supplierName)
    {
        var collection = await SupplierIndexSerializer.LoadCollectionAsync(directoryPath, supplierName);
        return new UnifiedSupplierMatcher(collection);
    }

    /// <summary>
    /// Creates multiple matchers for all suppliers in a directory.
    /// </summary>
    public static async Task<Dictionary<string, UnifiedSupplierMatcher>> FromAllSuppliersAsync(string directoryPath)
    {
        var matchers = new Dictionary<string, UnifiedSupplierMatcher>(StringComparer.OrdinalIgnoreCase);
        var collections = await SupplierIndexSerializer.LoadAllCollectionsAsync(directoryPath);

        foreach (var collection in collections)
        {
            if (collection.TotalProducts > 0)
            {
                matchers[collection.SupplierName] = new UnifiedSupplierMatcher(collection);
            }
        }

        return matchers;
    }
}
