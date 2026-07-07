using System.Text.RegularExpressions;
using Domains.Enums;
using Microsoft.Extensions.Logging;

namespace VWare.Crawler.Service.Core.AI.Training;

/// <summary>
/// Trains a link matcher by analyzing verified mappings and learning patterns.
/// </summary>
public sealed class LinkMatcherTrainer
{
    private readonly ILogger<LinkMatcherTrainer> _logger;

    public LinkMatcherTrainer(ILogger<LinkMatcherTrainer> logger)
    {
        _logger = logger;
    }

    /// <summary>
    /// Trains a link matching model from verified mappings.
    /// </summary>
    public TrainedLinkModel Train(TrainingDataSet trainingData, Shop targetShop)
    {
        var mappings = trainingData.GetMappingsForShop(targetShop);

        if (mappings.Count == 0)
        {
            _logger.LogWarning("No training data available for {Shop}", targetShop);
            return new TrainedLinkModel(
                targetShop,
                new Dictionary<string, string>(),
                new List<LearnedSlugPattern>(),
                new Dictionary<string, List<SlugScore>>());
        }

        _logger.LogInformation(
            "Training link matcher for {Shop} with {Count} verified mappings",
            targetShop, mappings.Count);

        // Build lookup tables
        var exactMatches = BuildExactMatchLookup(mappings, targetShop);
        var slugPatterns = LearnSlugPatterns(mappings, targetShop);
        var tokenToSlugMap = BuildTokenToSlugMap(mappings, targetShop);

        _logger.LogInformation(
            "Trained model for {Shop}: {ExactMatches} exact matches, {Patterns} patterns, {TokenMaps} token mappings",
            targetShop, exactMatches.Count, slugPatterns.Count, tokenToSlugMap.Count);

        return new TrainedLinkModel(targetShop, exactMatches, slugPatterns, tokenToSlugMap);
    }

    /// <summary>
    /// Builds a lookup from normalized product name to verified URL.
    /// </summary>
    private Dictionary<string, string> BuildExactMatchLookup(
        IReadOnlyList<VerifiedProductMapping> mappings,
        Shop shop)
    {
        var lookup = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

        foreach (var mapping in mappings)
        {
            if (!mapping.VerifiedLinks.TryGetValue(shop, out var link))
                continue;

            // Normalize the product name for lookup
            var normalizedName = NormalizeProductName(mapping.SourceProductName);

            // Store the first occurrence (in case of duplicates)
            if (!lookup.ContainsKey(normalizedName))
            {
                lookup[normalizedName] = link;
            }
        }

        return lookup;
    }

    /// <summary>
    /// Learns URL slug patterns from verified mappings.
    /// Groups products by their URL slug to find common patterns.
    /// </summary>
    private List<LearnedSlugPattern> LearnSlugPatterns(
        IReadOnlyList<VerifiedProductMapping> mappings,
        Shop shop)
    {
        var patterns = new List<LearnedSlugPattern>();

        // Group mappings by URL slug
        var bySlug = mappings
            .Select(m => (Mapping: m, Slug: m.GetUrlSlug(shop)))
            .Where(x => !string.IsNullOrEmpty(x.Slug))
            .GroupBy(x => x.Slug!)
            .ToList();

        foreach (var group in bySlug)
        {
            var slug = group.Key;
            var examples = group.Select(x => x.Mapping).ToList();

            // Extract common features from all products with this slug
            var commonFeatures = ExtractCommonFeatures(examples);

            if (commonFeatures.Count > 0)
            {
                patterns.Add(new LearnedSlugPattern
                {
                    Slug = slug,
                    RequiredTokens = commonFeatures,
                    ExampleCount = examples.Count,
                    ExampleUrl = examples.First().VerifiedLinks[shop]
                });
            }
        }

        // Sort by confidence (more examples = higher confidence)
        return patterns.OrderByDescending(p => p.ExampleCount).ToList();
    }

    /// <summary>
    /// Builds a map from product tokens to URL slugs.
    /// </summary>
    private Dictionary<string, List<SlugScore>> BuildTokenToSlugMap(
        IReadOnlyList<VerifiedProductMapping> mappings,
        Shop shop)
    {
        var tokenToSlug = new Dictionary<string, List<SlugScore>>(StringComparer.OrdinalIgnoreCase);

        foreach (var mapping in mappings)
        {
            var slug = mapping.GetUrlSlug(shop);
            if (string.IsNullOrEmpty(slug))
                continue;

            // Extract key tokens from the product name
            var tokens = ExtractKeyTokens(mapping.SourceProductName, mapping.Brand);

            foreach (var token in tokens)
            {
                if (!tokenToSlug.TryGetValue(token, out var slugList))
                {
                    slugList = [];
                    tokenToSlug[token] = slugList;
                }

                var existing = slugList.FirstOrDefault(s => s.Slug == slug);
                if (existing != null)
                {
                    existing.Count++;
                }
                else
                {
                    slugList.Add(new SlugScore { Slug = slug, Count = 1 });
                }
            }
        }

        // Sort each slug list by count
        foreach (var list in tokenToSlug.Values)
        {
            list.Sort((a, b) => b.Count.CompareTo(a.Count));
        }

        return tokenToSlug;
    }

    /// <summary>
    /// Extracts common features from products sharing the same URL.
    /// </summary>
    private static HashSet<string> ExtractCommonFeatures(List<VerifiedProductMapping> examples)
    {
        if (examples.Count == 0)
            return [];

        // Start with tokens from first example
        var tokens = ExtractKeyTokens(examples[0].SourceProductName, examples[0].Brand);
        var common = new HashSet<string>(tokens, StringComparer.OrdinalIgnoreCase);

        // Intersect with tokens from other examples
        for (var i = 1; i < examples.Count && common.Count > 0; i++)
        {
            var otherTokens = ExtractKeyTokens(examples[i].SourceProductName, examples[i].Brand);
            common.IntersectWith(otherTokens);
        }

        return common;
    }

    /// <summary>
    /// Extracts key identifying tokens from a product name.
    /// </summary>
    private static HashSet<string> ExtractKeyTokens(string productName, string? brand)
    {
        var tokens = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        // Add brand
        if (!string.IsNullOrWhiteSpace(brand))
        {
            tokens.Add(brand.ToLowerInvariant());
        }

        // Normalize the name
        var normalized = NormalizeProductName(productName);

        // Extract model patterns
        ExtractModelTokens(normalized, tokens);

        // Extract spec tokens (storage, RAM, network)
        ExtractSpecTokens(normalized, tokens);

        return tokens;
    }

    /// <summary>
    /// Extracts model-related tokens.
    /// </summary>
    private static void ExtractModelTokens(string name, HashSet<string> tokens)
    {
        // Samsung Galaxy patterns
        var galaxyMatch = Regex.Match(name, @"galaxy\s*([a-z]?\d+\s*(?:ultra|plus|\+|pro|fe|lite|max)?)", RegexOptions.IgnoreCase);
        if (galaxyMatch.Success)
        {
            tokens.Add("galaxy");
            tokens.Add(galaxyMatch.Groups[1].Value.Replace(" ", "").ToLowerInvariant());
        }

        // iPhone patterns
        var iphoneMatch = Regex.Match(name, @"iphone\s*(\d+\s*(?:pro\s*max|pro|plus|mini)?)", RegexOptions.IgnoreCase);
        if (iphoneMatch.Success)
        {
            tokens.Add("iphone");
            tokens.Add(iphoneMatch.Groups[1].Value.Replace(" ", "").ToLowerInvariant());
        }

        // Xiaomi patterns
        var redmiMatch = Regex.Match(name, @"redmi\s*(note\s*)?\d+\s*[a-z]?\s*(pro|plus|\+|ultra)?", RegexOptions.IgnoreCase);
        if (redmiMatch.Success)
        {
            tokens.Add("redmi");
            tokens.Add(redmiMatch.Value.Replace(" ", "").ToLowerInvariant());
        }

        // Poco patterns
        var pocoMatch = Regex.Match(name, @"poco\s*([a-z]?\d+\s*(pro|ultra)?)", RegexOptions.IgnoreCase);
        if (pocoMatch.Success)
        {
            tokens.Add("poco");
            tokens.Add(pocoMatch.Groups[1].Value.Replace(" ", "").ToLowerInvariant());
        }

        // AirPods patterns
        var airpodsMatch = Regex.Match(name, @"airpods?\s*(pro\s*\d*|max|\d+)?", RegexOptions.IgnoreCase);
        if (airpodsMatch.Success)
        {
            tokens.Add("airpods");
            if (!string.IsNullOrWhiteSpace(airpodsMatch.Groups[1].Value))
            {
                tokens.Add(airpodsMatch.Groups[1].Value.Replace(" ", "").ToLowerInvariant());
            }
        }

        // Galaxy Buds patterns
        var budsMatch = Regex.Match(name, @"buds\s*(\d*\s*(pro|fe|plus|\+)?)", RegexOptions.IgnoreCase);
        if (budsMatch.Success)
        {
            tokens.Add("buds");
            if (!string.IsNullOrWhiteSpace(budsMatch.Groups[1].Value))
            {
                tokens.Add(budsMatch.Groups[1].Value.Replace(" ", "").ToLowerInvariant());
            }
        }

        // Generic variant tokens
        if (name.Contains("pro", StringComparison.OrdinalIgnoreCase)) tokens.Add("pro");
        if (name.Contains("plus", StringComparison.OrdinalIgnoreCase)) tokens.Add("plus");
        if (name.Contains("ultra", StringComparison.OrdinalIgnoreCase)) tokens.Add("ultra");
        if (name.Contains("max", StringComparison.OrdinalIgnoreCase)) tokens.Add("max");
        if (name.Contains("lite", StringComparison.OrdinalIgnoreCase)) tokens.Add("lite");
        if (name.Contains("fe", StringComparison.OrdinalIgnoreCase)) tokens.Add("fe");
    }

    /// <summary>
    /// Extracts spec-related tokens (storage, RAM, network).
    /// </summary>
    private static void ExtractSpecTokens(string name, HashSet<string> tokens)
    {
        // Storage patterns
        var storageMatch = Regex.Match(name, @"(\d+)\s*(gb|گیگ)", RegexOptions.IgnoreCase);
        if (storageMatch.Success)
        {
            var value = int.Parse(storageMatch.Groups[1].Value);
            if (value is 32 or 64 or 128 or 256 or 512 or 1024)
            {
                tokens.Add($"{value}gb");
            }
        }

        // RAM patterns
        var ramMatch = Regex.Match(name, @"(\d+)\s*(gb)?\s*ram", RegexOptions.IgnoreCase);
        if (ramMatch.Success)
        {
            tokens.Add($"{ramMatch.Groups[1].Value}ram");
        }

        // Network patterns
        if (name.Contains("5g", StringComparison.OrdinalIgnoreCase))
            tokens.Add("5g");
        else if (name.Contains("4g", StringComparison.OrdinalIgnoreCase))
            tokens.Add("4g");
    }

    /// <summary>
    /// Normalizes a product name for consistent matching.
    /// </summary>
    private static string NormalizeProductName(string name)
    {
        if (string.IsNullOrWhiteSpace(name))
            return string.Empty;

        // Convert Persian digits
        var result = ConvertPersianDigits(name);

        // Normalize whitespace
        result = Regex.Replace(result, @"\s+", " ").Trim().ToLowerInvariant();

        return result;
    }

    private static string ConvertPersianDigits(string text)
    {
        var chars = text.ToCharArray();
        for (var i = 0; i < chars.Length; i++)
        {
            chars[i] = chars[i] switch
            {
                '۰' or '٠' => '0',
                '۱' or '١' => '1',
                '۲' or '٢' => '2',
                '۳' or '٣' => '3',
                '۴' or '٤' => '4',
                '۵' or '٥' => '5',
                '۶' or '٦' => '6',
                '۷' or '٧' => '7',
                '۸' or '٨' => '8',
                '۹' or '٩' => '9',
                _ => chars[i]
            };
        }
        return new string(chars);
    }
}

/// <summary>
/// A learned URL slug pattern.
/// </summary>
public sealed record LearnedSlugPattern
{
    /// <summary>
    /// The URL slug (e.g., "apple-airpods-pro-3-bluetooth-handsfree").
    /// </summary>
    public required string Slug { get; init; }

    /// <summary>
    /// Tokens that must be present in a product name to match this slug.
    /// </summary>
    public required IReadOnlySet<string> RequiredTokens { get; init; }

    /// <summary>
    /// Number of training examples with this slug.
    /// </summary>
    public int ExampleCount { get; init; }

    /// <summary>
    /// A full example URL for this slug.
    /// </summary>
    public required string ExampleUrl { get; init; }
}

/// <summary>
/// Score for a slug based on token matches.
/// </summary>
public sealed class SlugScore
{
    public required string Slug { get; init; }
    public int Count { get; set; }
}

/// <summary>
/// A trained model for link matching.
/// </summary>
public sealed class TrainedLinkModel
{
    public TrainedLinkModel(
        Shop shop,
        IReadOnlyDictionary<string, string> exactMatches,
        IReadOnlyList<LearnedSlugPattern> slugPatterns,
        IReadOnlyDictionary<string, List<SlugScore>> tokenToSlugMap)
    {
        Shop = shop;
        ExactMatches = exactMatches;
        SlugPatterns = slugPatterns;
        TokenToSlugMap = tokenToSlugMap;
    }

    public Shop Shop { get; }
    public IReadOnlyDictionary<string, string> ExactMatches { get; }
    public IReadOnlyList<LearnedSlugPattern> SlugPatterns { get; }
    public IReadOnlyDictionary<string, List<SlugScore>> TokenToSlugMap { get; }

    /// <summary>
    /// Whether the model has any training data.
    /// </summary>
    public bool HasTrainingData => ExactMatches.Count > 0 || SlugPatterns.Count > 0;

    /// <summary>
    /// Gets statistics about the model.
    /// </summary>
    public string GetStats()
    {
        return $"{Shop}: {ExactMatches.Count} exact, {SlugPatterns.Count} patterns, {TokenToSlugMap.Count} token maps";
    }
}
