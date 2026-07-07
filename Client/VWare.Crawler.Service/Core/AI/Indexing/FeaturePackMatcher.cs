using System.Text.Json;
using VWare.Crawler.Service.Core.AI.Indexing.FeaturePacks;

namespace VWare.Crawler.Service.Core.AI.Indexing;

/// <summary>
/// Result of matching a SnappShop product against Digikala reference.
/// </summary>
public class FeaturePackMatchResult
{
    /// <summary>SnappShop source product.</summary>
    public SnappShopReferenceProduct SnappShopProduct { get; set; } = null!;

    /// <summary>SnappShop feature pack.</summary>
    public BaseFeaturePack? SnappShopFeaturePack { get; set; }

    /// <summary>Best matching Digikala product.</summary>
    public DigikalaReferenceProduct? DigikalaProduct { get; set; }

    /// <summary>Digikala feature pack.</summary>
    public BaseFeaturePack? DigikalaFeaturePack { get; set; }

    /// <summary>Match result details.</summary>
    public MatchResult? MatchDetails { get; set; }

    /// <summary>Top N alternative matches.</summary>
    public List<(DigikalaReferenceProduct Product, MatchResult Match)> TopMatches { get; set; } = new();

    /// <summary>Digikala URL if matched.</summary>
    public string? DigikalaUrl => DigikalaProduct?.Url;

    /// <summary>Digikala DKP (product code) if matched.</summary>
    public string? DigikalaDkp => DigikalaProduct?.Url != null ? ExtractDkpFromUrl(DigikalaProduct.Url) : null;

    private static string? ExtractDkpFromUrl(string url)
    {
        var match = System.Text.RegularExpressions.Regex.Match(url, @"dkp-(\d+)", System.Text.RegularExpressions.RegexOptions.IgnoreCase);
        return match.Success ? match.Groups[1].Value : null;
    }

    /// <summary>Match confidence level.</summary>
    public MatchConfidence Confidence => MatchDetails?.Confidence ?? MatchConfidence.None;

    /// <summary>Match score (0-100).</summary>
    public int Score => MatchDetails?.Score ?? 0;

    /// <summary>Is this a confident match ready for automation?</summary>
    public bool IsConfidentMatch => MatchDetails?.IsConfidentMatch == true;

    /// <summary>Is this a probable match for manual review?</summary>
    public bool IsProbableMatch => MatchDetails?.IsProbableMatch == true;

    /// <summary>Reason if no match found.</summary>
    public string? NoMatchReason { get; set; }
}

/// <summary>
/// Batch result for matching multiple products.
/// </summary>
public class FeaturePackBatchMatchResult
{
    public DateTime ProcessedAt { get; set; } = DateTime.UtcNow;
    public string SnappShopCategory { get; set; } = string.Empty;
    public string DigikalaCategory { get; set; } = string.Empty;
    public int TotalProducts { get; set; }
    public int ConfidentMatches { get; set; }
    public int ProbableMatches { get; set; }
    public int NoMatches { get; set; }
    public int Errors { get; set; }
    public List<FeaturePackMatchResult> Results { get; set; } = new();

    public double ConfidentMatchRate => TotalProducts > 0 ? (double)ConfidentMatches / TotalProducts * 100 : 0;
    public double ProbableMatchRate => TotalProducts > 0 ? (double)ProbableMatches / TotalProducts * 100 : 0;
    public double NoMatchRate => TotalProducts > 0 ? (double)NoMatches / TotalProducts * 100 : 0;
}

/// <summary>
/// Matches SnappShop indexed products against Digikala indexed products using FeaturePacks.
/// Flow: SnappShop Index → FeaturePack ↔ FeaturePack ← Digikala Index
/// </summary>
public class FeaturePackMatcher
{
    private readonly ProductMatcher _productMatcher;
    private readonly Dictionary<string, DigikalaReferenceProduct> _digikalaByDkp;
    private readonly Dictionary<string, List<DigikalaReferenceProduct>> _digikalaByBrand;

    public FeaturePackMatcher(
        IEnumerable<DigikalaReferenceIndex> digikalaIndexes)
    {
        var allDigikalaProducts = digikalaIndexes
            .SelectMany(idx => idx.GetMatchableProducts())
            .ToList();

        // Build ProductMatcher from Digikala feature packs
        var digikalaFeaturePacks = allDigikalaProducts
            .Where(p => FeaturePackFactory.IsSupported(p.CategoryCode))
            .Select(FeaturePackFactory.FromDigikalaProduct)
            .ToList();

        _productMatcher = new ProductMatcher(digikalaFeaturePacks);

        // Build lookup indexes
        _digikalaByDkp = allDigikalaProducts
            .Select(p => (Product: p, Dkp: ExtractDkp(p.Url)))
            .Where(x => x.Dkp != null)
            .GroupBy(x => x.Dkp!)
            .ToDictionary(g => g.Key, g => g.First().Product, StringComparer.OrdinalIgnoreCase);

        _digikalaByBrand = allDigikalaProducts
            .Where(p => !string.IsNullOrEmpty(p.BrandCode))
            .GroupBy(p => p.BrandCode.ToLowerInvariant())
            .ToDictionary(g => g.Key, g => g.ToList(), StringComparer.OrdinalIgnoreCase);
    }

    /// <summary>
    /// Matches a single SnappShop product against Digikala references.
    /// </summary>
    public FeaturePackMatchResult Match(SnappShopReferenceProduct snappShopProduct)
    {
        var result = new FeaturePackMatchResult
        {
            SnappShopProduct = snappShopProduct
        };

        // Convert to FeaturePack
        var snappShopPack = SnappShopFeaturePackConverter.ToFeaturePack(snappShopProduct);
        if (snappShopPack == null)
        {
            result.NoMatchReason = $"Unsupported category: {snappShopProduct.CategoryCode}";
            return result;
        }

        result.SnappShopFeaturePack = snappShopPack;

        // Find matches using ProductMatcher
        var matchResult = _productMatcher.FindBestMatch(snappShopPack);
        if (matchResult.Confidence == MatchConfidence.None)
        {
            result.NoMatchReason = "No matching Digikala product found";
            return result;
        }

        result.MatchDetails = matchResult;
        result.DigikalaFeaturePack = matchResult.MatchedProduct;

        // Find the original Digikala product
        if (matchResult.MatchedProduct?.Url != null)
        {
            var dkp = ExtractDkp(matchResult.MatchedProduct.Url);
            if (dkp != null && _digikalaByDkp.TryGetValue(dkp, out var digikalaProduct))
            {
                result.DigikalaProduct = digikalaProduct;
            }
        }

        // Get top N matches
        var allMatches = _productMatcher.FindAllMatches(snappShopPack, 5);
        foreach (var match in allMatches)
        {
            if (match.MatchedProduct?.Url != null)
            {
                var dkp = ExtractDkp(match.MatchedProduct.Url);
                if (dkp != null && _digikalaByDkp.TryGetValue(dkp, out var product))
                {
                    result.TopMatches.Add((product, match));
                }
            }
        }

        return result;
    }

    /// <summary>
    /// Matches all products from a SnappShop index against Digikala references.
    /// </summary>
    public FeaturePackBatchMatchResult MatchAll(SnappShopReferenceIndex snappShopIndex, int? maxProducts = null)
    {
        var result = new FeaturePackBatchMatchResult
        {
            SnappShopCategory = snappShopIndex.CategoryCode
        };

        var products = snappShopIndex.GetMatchableProducts();
        if (maxProducts.HasValue)
            products = products.Take(maxProducts.Value);

        foreach (var product in products)
        {
            result.TotalProducts++;

            try
            {
                var matchResult = Match(product);
                result.Results.Add(matchResult);

                if (matchResult.IsConfidentMatch)
                    result.ConfidentMatches++;
                else if (matchResult.IsProbableMatch)
                    result.ProbableMatches++;
                else
                    result.NoMatches++;
            }
            catch
            {
                result.Errors++;
            }
        }

        return result;
    }

    /// <summary>
    /// Matches products from multiple SnappShop indexes.
    /// </summary>
    public List<FeaturePackBatchMatchResult> MatchAllIndexes(
        IEnumerable<SnappShopReferenceIndex> snappShopIndexes,
        int? maxProductsPerCategory = null)
    {
        return snappShopIndexes
            .Select(idx => MatchAll(idx, maxProductsPerCategory))
            .ToList();
    }

    private static string? ExtractDkp(string url)
    {
        var match = System.Text.RegularExpressions.Regex.Match(url, @"dkp-(\d+)", System.Text.RegularExpressions.RegexOptions.IgnoreCase);
        return match.Success ? match.Groups[1].Value : null;
    }
}

/// <summary>
/// Builder for creating FeaturePackMatcher from index files.
/// </summary>
public static class FeaturePackMatcherBuilder
{
    /// <summary>
    /// Creates a matcher from Digikala reference JSON files.
    /// </summary>
    public static async Task<FeaturePackMatcher> FromDigikalaReferencesAsync(string directoryPath)
    {
        var indexes = new List<DigikalaReferenceIndex>();

        foreach (var file in Directory.GetFiles(directoryPath, "digikala_*_reference.json"))
        {
            try
            {
                var json = await File.ReadAllTextAsync(file);
                var index = JsonSerializer.Deserialize<DigikalaReferenceIndex>(json);
                if (index != null)
                {
                    index.BuildIndexes();
                    indexes.Add(index);
                }
            }
            catch
            {
                // Skip invalid files
            }
        }

        return new FeaturePackMatcher(indexes);
    }

    /// <summary>
    /// Creates a matcher from pre-loaded indexes.
    /// </summary>
    public static FeaturePackMatcher FromIndexes(IEnumerable<DigikalaReferenceIndex> digikalaIndexes)
    {
        return new FeaturePackMatcher(digikalaIndexes);
    }
}

/// <summary>
/// Orchestrates the full indexing and matching workflow.
/// </summary>
public class SnappShopDigikalaMatchingService
{
    private readonly SnappShopIndexer _snappShopIndexer;
    private readonly string _digikalaReferencePath;
    private readonly string _snappShopIndexPath;

    public SnappShopDigikalaMatchingService(
        string digikalaReferencePath,
        string snappShopIndexPath)
    {
        _snappShopIndexer = new SnappShopIndexer();
        _digikalaReferencePath = digikalaReferencePath;
        _snappShopIndexPath = snappShopIndexPath;
    }

    /// <summary>
    /// Step 1: Index SnappShop products from Robot sheet.
    /// </summary>
    public async Task<Dictionary<string, SnappShopReferenceIndex>> IndexSnappShopProductsAsync(
        VWare.Crawler.Service.Domain.RobotDataModel robotData)
    {
        var indexes = _snappShopIndexer.IndexFromRobotData(robotData);
        await _snappShopIndexer.SaveIndexesAsync(indexes, _snappShopIndexPath);

        Console.WriteLine($"Indexed {indexes.Values.Sum(i => i.TotalProducts)} SnappShop products across {indexes.Count} categories:");
        foreach (var (category, index) in indexes)
        {
            Console.WriteLine($"  {category}: {index.TotalProducts} products (High: {index.HighConfidenceCount}, Medium: {index.MediumConfidenceCount}, Low: {index.LowConfidenceCount})");
        }

        return indexes;
    }

    /// <summary>
    /// Step 2: Run matching between SnappShop and Digikala indexes.
    /// </summary>
    public async Task<List<FeaturePackBatchMatchResult>> RunMatchingAsync(int? maxProductsPerCategory = null)
    {
        // Load Digikala references
        var matcher = await FeaturePackMatcherBuilder.FromDigikalaReferencesAsync(_digikalaReferencePath);

        // Load SnappShop indexes
        var snappShopIndexes = await _snappShopIndexer.LoadAllIndexesAsync(_snappShopIndexPath);

        // Run matching
        var results = matcher.MatchAllIndexes(snappShopIndexes, maxProductsPerCategory);

        // Print summary
        Console.WriteLine("\nMatching Results:");
        foreach (var batch in results)
        {
            Console.WriteLine($"\n{batch.SnappShopCategory}:");
            Console.WriteLine($"  Total: {batch.TotalProducts}");
            Console.WriteLine($"  Confident: {batch.ConfidentMatches} ({batch.ConfidentMatchRate:F1}%)");
            Console.WriteLine($"  Probable: {batch.ProbableMatches} ({batch.ProbableMatchRate:F1}%)");
            Console.WriteLine($"  No Match: {batch.NoMatches} ({batch.NoMatchRate:F1}%)");
            Console.WriteLine($"  Errors: {batch.Errors}");
        }

        return results;
    }

    /// <summary>
    /// Export match results to JSON.
    /// </summary>
    public async Task ExportResultsAsync(List<FeaturePackBatchMatchResult> results, string outputPath)
    {
        var options = new JsonSerializerOptions
        {
            WriteIndented = true,
            Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping
        };

        // Export confident matches (ready for automation)
        var confidentMatches = results
            .SelectMany(r => r.Results)
            .Where(r => r.IsConfidentMatch)
            .Select(r => new
            {
                SnappShopId = r.SnappShopProduct.ProductId,
                SnappShopRowNumber = r.SnappShopProduct.RowNumber,
                SnappShopTitle = r.SnappShopProduct.TitleFa,
                SnappShopUrl = r.SnappShopProduct.Url,
                DigikalaUrl = r.DigikalaUrl,
                DigikalaDkp = r.DigikalaDkp,
                DigikalaTitle = r.DigikalaProduct?.TitleFa,
                MatchScore = r.Score,
                MatchConfidence = r.Confidence.ToString()
            })
            .ToList();

        await File.WriteAllTextAsync(
            Path.Combine(outputPath, "confident_matches.json"),
            JsonSerializer.Serialize(confidentMatches, options));

        // Export probable matches (for manual review)
        var probableMatches = results
            .SelectMany(r => r.Results)
            .Where(r => r.IsProbableMatch && !r.IsConfidentMatch)
            .Select(r => new
            {
                SnappShopId = r.SnappShopProduct.ProductId,
                SnappShopRowNumber = r.SnappShopProduct.RowNumber,
                SnappShopTitle = r.SnappShopProduct.TitleFa,
                SnappShopUrl = r.SnappShopProduct.Url,
                DigikalaUrl = r.DigikalaUrl,
                DigikalaDkp = r.DigikalaDkp,
                DigikalaTitle = r.DigikalaProduct?.TitleFa,
                MatchScore = r.Score,
                MatchConfidence = r.Confidence.ToString(),
                TopAlternatives = r.TopMatches.Take(3).Select(m => new
                {
                    Url = m.Product.Url,
                    Title = m.Product.TitleFa,
                    Score = m.Match.Score
                })
            })
            .ToList();

        await File.WriteAllTextAsync(
            Path.Combine(outputPath, "probable_matches.json"),
            JsonSerializer.Serialize(probableMatches, options));

        // Export no matches (for investigation)
        var noMatches = results
            .SelectMany(r => r.Results)
            .Where(r => !r.IsConfidentMatch && !r.IsProbableMatch)
            .Select(r => new
            {
                SnappShopId = r.SnappShopProduct.ProductId,
                SnappShopRowNumber = r.SnappShopProduct.RowNumber,
                SnappShopTitle = r.SnappShopProduct.TitleFa,
                SnappShopUrl = r.SnappShopProduct.Url,
                Category = r.SnappShopProduct.CategoryCode,
                Brand = r.SnappShopProduct.Brand,
                Model = r.SnappShopProduct.Model,
                Reason = r.NoMatchReason
            })
            .ToList();

        await File.WriteAllTextAsync(
            Path.Combine(outputPath, "no_matches.json"),
            JsonSerializer.Serialize(noMatches, options));

        Console.WriteLine($"\nExported results to {outputPath}:");
        Console.WriteLine($"  confident_matches.json: {confidentMatches.Count} products");
        Console.WriteLine($"  probable_matches.json: {probableMatches.Count} products");
        Console.WriteLine($"  no_matches.json: {noMatches.Count} products");
    }
}
