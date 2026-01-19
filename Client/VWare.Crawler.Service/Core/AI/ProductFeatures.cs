using System.Text.Json.Serialization;

namespace VWare.Crawler.Service.Core.AI;

/// <summary>
/// Extracted and normalized product features for matching.
/// Ported from Python FeaturePack concept in the LinkMatching draft.
/// </summary>
public sealed record ProductFeatures
{
    /// <summary>
    /// Original product title as extracted from source.
    /// </summary>
    public string Title { get; init; } = string.Empty;

    /// <summary>
    /// Normalized canonical brand name (e.g., Samsung, Xiaomi, Apple).
    /// </summary>
    public string? Brand { get; init; }

    /// <summary>
    /// Base model identifier (e.g., "Redmi Note 13", "Galaxy A54").
    /// </summary>
    public string? Model { get; init; }

    /// <summary>
    /// Model number/code if present (e.g., "SM-A546B").
    /// </summary>
    public string? ModelNumber { get; init; }

    /// <summary>
    /// Product variants (Pro, Plus, Ultra, Max, Lite, Mini, SE, FE).
    /// </summary>
    public IReadOnlySet<string> Variants { get; init; } = new HashSet<string>();

    /// <summary>
    /// Storage capacity in GB.
    /// </summary>
    public int? StorageGb { get; init; }

    /// <summary>
    /// RAM capacity in GB.
    /// </summary>
    public int? RamGb { get; init; }

    /// <summary>
    /// Network type (4G or 5G).
    /// </summary>
    public NetworkType? Network { get; init; }

    /// <summary>
    /// Extracted color names (both Persian and English).
    /// </summary>
    public IReadOnlyList<string> Colors { get; init; } = [];

    /// <summary>
    /// Country/region of manufacture or distribution.
    /// </summary>
    public string? CountryToken { get; init; }

    /// <summary>
    /// Part number / SKU if available.
    /// </summary>
    public string? PartNumber { get; init; }

    /// <summary>
    /// Warranty in months if specified.
    /// </summary>
    public int? WarrantyMonths { get; init; }

    /// <summary>
    /// Category or product type (e.g., "Mobile", "Tablet", "Smartwatch").
    /// </summary>
    public string? Category { get; init; }

    /// <summary>
    /// Source URL from which features were extracted.
    /// </summary>
    public string? SourceUrl { get; init; }

    /// <summary>
    /// Confidence score of feature extraction (0-10).
    /// </summary>
    public double ExtractionConfidence { get; init; } = 10.0;

    /// <summary>
    /// Creates a search-friendly query string from features.
    /// </summary>
    public string ToSearchQuery(bool includeSpecs = true)
    {
        var parts = new List<string>();

        if (!string.IsNullOrWhiteSpace(Brand))
            parts.Add(Brand);

        if (!string.IsNullOrWhiteSpace(Model))
            parts.Add(Model);

        if (Variants.Count > 0)
            parts.AddRange(Variants);

        if (includeSpecs)
        {
            if (StorageGb.HasValue)
                parts.Add($"{StorageGb}GB");

            if (RamGb.HasValue)
                parts.Add($"{RamGb}GB RAM");
        }

        return string.Join(" ", parts);
    }

    /// <summary>
    /// Creates a concise signature for logging/debugging.
    /// </summary>
    public string ToSignature()
    {
        var parts = new List<string>();

        if (!string.IsNullOrWhiteSpace(Brand))
            parts.Add(Brand);

        if (!string.IsNullOrWhiteSpace(Model))
            parts.Add(Model);

        if (Variants.Count > 0)
            parts.Add($"[{string.Join(",", Variants)}]");

        if (StorageGb.HasValue)
            parts.Add($"{StorageGb}GB");

        if (RamGb.HasValue)
            parts.Add($"{RamGb}R");

        if (Network.HasValue)
            parts.Add(Network.Value.ToString());

        return string.Join(" ", parts);
    }
}

/// <summary>
/// Network connectivity type.
/// </summary>
public enum NetworkType
{
    /// <summary>4G LTE connectivity.</summary>
    FourG,

    /// <summary>5G connectivity.</summary>
    FiveG
}

/// <summary>
/// Result of comparing two ProductFeatures for matching.
/// </summary>
public sealed record FeatureMatchResult
{
    /// <summary>
    /// Overall match score (0-10).
    /// </summary>
    public double Score { get; init; }

    /// <summary>
    /// Whether the match passes hard rejection rules.
    /// </summary>
    public bool PassesHardChecks { get; init; }

    /// <summary>
    /// Reasons for score adjustments or rejections.
    /// </summary>
    public IReadOnlyList<string> Reasons { get; init; } = [];

    /// <summary>
    /// Individual feature match scores.
    /// </summary>
    public FeatureScores FeatureScores { get; init; } = new();

    /// <summary>
    /// Creates a rejection result with specified reason.
    /// </summary>
    public static FeatureMatchResult Reject(string reason) => new()
    {
        Score = 0,
        PassesHardChecks = false,
        Reasons = [reason]
    };

    /// <summary>
    /// Creates a successful match result.
    /// </summary>
    public static FeatureMatchResult Match(double score, FeatureScores scores, IEnumerable<string>? reasons = null) => new()
    {
        Score = score,
        PassesHardChecks = true,
        FeatureScores = scores,
        Reasons = reasons?.ToList() ?? []
    };
}

/// <summary>
/// Individual feature match scores.
/// </summary>
public sealed record FeatureScores
{
    public double Brand { get; init; }
    public double Model { get; init; }
    public double ModelNumber { get; init; }
    public double Storage { get; init; }
    public double Ram { get; init; }
    public double Variant { get; init; }
    public double Network { get; init; }
    public double Color { get; init; }
}
