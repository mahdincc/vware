using System.Text.Json.Serialization;

namespace VWare.Crawler.Service.Core.AI.Training.Reports;

/// <summary>
/// Outcome of comparing predicted link vs ground truth.
/// </summary>
public enum MatchOutcome
{
    /// <summary>Prediction matches ground truth.</summary>
    Match,

    /// <summary>Prediction does not match ground truth.</summary>
    Mismatch,

    /// <summary>No prediction was made (no candidate found).</summary>
    Missing,

    /// <summary>Multiple candidates with similar scores, unclear which is correct.</summary>
    Ambiguous
}

/// <summary>
/// Type of decision that led to the match/mismatch outcome.
/// </summary>
public enum DecisionType
{
    /// <summary>Exact match on normalized product name lookup.</summary>
    ExactMatch,

    /// <summary>Match based on canonical URL comparison.</summary>
    CanonicalMatch,

    /// <summary>Match based on learned slug patterns.</summary>
    PatternMatch,

    /// <summary>Match based on token scoring.</summary>
    TokenScoringMatch,

    /// <summary>AI fallback was used for matching.</summary>
    AIUsedFallback,

    /// <summary>Hard rejection rule triggered (brand/model/variant mismatch).</summary>
    HardRejectTriggered,

    /// <summary>No candidates were found during search.</summary>
    NoCandidateFound,

    /// <summary>Multiple candidates with ambiguous scores.</summary>
    AmbiguousCandidates
}

/// <summary>
/// Candidate URL evaluated during matching.
/// </summary>
public sealed record CandidateInfo
{
    /// <summary>Original URL.</summary>
    public required string Url { get; init; }

    /// <summary>Canonical form of URL.</summary>
    public required string Canonical { get; init; }

    /// <summary>Match score (0-10).</summary>
    public double Score { get; init; }

    /// <summary>Notes about this candidate.</summary>
    public string? Notes { get; init; }
}

/// <summary>
/// Extracted product attributes used for matching.
/// </summary>
public sealed record ExtractedAttributes
{
    public string? Brand { get; init; }
    public string? Model { get; init; }
    public string? Network { get; init; }
    public int? RamGb { get; init; }
    public int? StorageGb { get; init; }
    public IReadOnlyList<string> Variants { get; init; } = [];
    public string? Category { get; init; }
    public IReadOnlyList<string> Colors { get; init; } = [];
}

/// <summary>
/// Result of hard rejection checks comparing source vs candidate attributes.
/// </summary>
public sealed record HardRejectChecks
{
    public AttributeCheck Brand { get; init; } = new();
    public AttributeCheck Model { get; init; } = new();
    public AttributeCheck Network { get; init; } = new();
    public AttributeCheck Ram { get; init; } = new();
    public AttributeCheck Storage { get; init; } = new();
    public AttributeCheck Variant { get; init; } = new();

    /// <summary>Which attribute triggered the hard reject, if any.</summary>
    public string? TriggeredBy { get; init; }

    /// <summary>Whether any hard reject was triggered.</summary>
    public bool Triggered => !string.IsNullOrEmpty(TriggeredBy);
}

/// <summary>
/// Single attribute comparison for hard reject checks.
/// </summary>
public sealed record AttributeCheck
{
    public string? SourceValue { get; init; }
    public string? CandidateValue { get; init; }
    public bool Equal { get; init; }
    public bool BothKnown { get; init; }
}

/// <summary>
/// Information about the dataset used for training/validation.
/// </summary>
public sealed record DatasetInfo
{
    /// <summary>Relative path to CSV file.</summary>
    public required string CsvPathRelative { get; init; }

    /// <summary>Hash of CSV file for reproducibility.</summary>
    public required string CsvHash { get; init; }

    /// <summary>Number of rows used from the dataset.</summary>
    public int RowsUsed { get; init; }

    /// <summary>UTC timestamp when report was generated.</summary>
    public required string GeneratedAtUtc { get; init; }

    /// <summary>Run ID for this validation run.</summary>
    public required string RunId { get; init; }
}

/// <summary>
/// Full explanation of a single match/mismatch decision.
/// </summary>
public sealed record MatchExplanation
{
    /// <summary>Target shop being matched against.</summary>
    public required string Shop { get; init; }

    /// <summary>Supplier name (same as shop for now).</summary>
    public required string Supplier { get; init; }

    /// <summary>Unique key for this item (row number or product ID hash).</summary>
    public required string ItemKey { get; init; }

    /// <summary>Original product title from SnappShop.</summary>
    public required string ProductTitle { get; init; }

    /// <summary>Ground truth URLs from the CSV (as entered by Mahdi).</summary>
    public IReadOnlyList<string> GroundTruthUrls { get; init; } = [];

    /// <summary>Ground truth URLs in canonical form.</summary>
    public IReadOnlyList<string> GroundTruthCanonical { get; init; } = [];

    /// <summary>URL predicted by the matcher.</summary>
    public string? PredictedUrl { get; init; }

    /// <summary>Predicted URL in canonical form.</summary>
    public string? PredictedCanonical { get; init; }

    /// <summary>Outcome of the comparison.</summary>
    public MatchOutcome Outcome { get; init; }

    /// <summary>Type of decision that led to this outcome.</summary>
    public DecisionType DecisionType { get; init; }

    /// <summary>Match score (0-10).</summary>
    public double? Score { get; init; }

    /// <summary>Breakdown of score components.</summary>
    public IReadOnlyDictionary<string, double> ScoreBreakdown { get; init; } = new Dictionary<string, double>();

    /// <summary>Extracted attributes from the source product.</summary>
    public ExtractedAttributes? ExtractedAttributes { get; init; }

    /// <summary>Results of hard rejection checks.</summary>
    public HardRejectChecks? HardRejectChecks { get; init; }

    /// <summary>Top candidates evaluated (sorted by score desc, then canonical url asc).</summary>
    public IReadOnlyList<CandidateInfo> TopCandidates { get; init; } = [];

    /// <summary>Human-readable reasoning for the decision (bullet points).</summary>
    public IReadOnlyList<string> Reasoning { get; init; } = [];

    /// <summary>Actionable recommendations for improvement.</summary>
    public IReadOnlyList<string> Recommendations { get; init; } = [];

    /// <summary>Information about the dataset used.</summary>
    public DatasetInfo? DatasetInfo { get; init; }

    /// <summary>Row number in the source CSV.</summary>
    public int RowNumber { get; init; }
}

/// <summary>
/// Summary statistics for a compliance validation run.
/// </summary>
public sealed record ComplianceSummary
{
    /// <summary>Target shop.</summary>
    public required string Shop { get; init; }

    /// <summary>Run ID for this validation.</summary>
    public required string RunId { get; init; }

    /// <summary>UTC timestamp when generated.</summary>
    public required string GeneratedAtUtc { get; init; }

    /// <summary>Total items evaluated.</summary>
    public int TotalEvaluated { get; init; }

    /// <summary>Number of correct matches.</summary>
    public int Matches { get; init; }

    /// <summary>Number of mismatches.</summary>
    public int Mismatches { get; init; }

    /// <summary>Number of missing predictions.</summary>
    public int Missing { get; init; }

    /// <summary>Number of ambiguous results.</summary>
    public int Ambiguous { get; init; }

    /// <summary>Top-1 accuracy (matches / total evaluated).</summary>
    public double Top1Accuracy { get; init; }

    /// <summary>Precision (matches / (matches + mismatches)).</summary>
    public double Precision { get; init; }

    /// <summary>Recall (matches / total evaluated).</summary>
    public double Recall { get; init; }

    /// <summary>Breakdown by decision type.</summary>
    public IReadOnlyDictionary<string, int> ByDecisionType { get; init; } = new Dictionary<string, int>();

    /// <summary>Breakdown by supplier host.</summary>
    public IReadOnlyDictionary<string, int> BySupplierHost { get; init; } = new Dictionary<string, int>();

    /// <summary>Top failure causes with counts.</summary>
    public IReadOnlyList<FailureCause> TopFailureCauses { get; init; } = [];

    /// <summary>Dataset information.</summary>
    public DatasetInfo? DatasetInfo { get; init; }
}

/// <summary>
/// A failure cause with its frequency.
/// </summary>
public sealed record FailureCause
{
    /// <summary>Description of the failure cause.</summary>
    public required string Cause { get; init; }

    /// <summary>Number of occurrences.</summary>
    public int Count { get; init; }

    /// <summary>Percentage of total failures.</summary>
    public double Percentage { get; init; }
}
