namespace VWare.Crawler.Service.Core.AI;

/// <summary>
/// Request for secondary match validation via GapGPT.
/// </summary>
public sealed record MatchValidationRequest
{
    /// <summary>
    /// Source product title (from SnappShop).
    /// </summary>
    public required string SourceTitle { get; init; }

    /// <summary>
    /// Candidate product title found by the primary matcher.
    /// </summary>
    public required string CandidateTitle { get; init; }

    /// <summary>
    /// Source product URL.
    /// </summary>
    public string? SourceUrl { get; init; }

    /// <summary>
    /// Candidate product URL.
    /// </summary>
    public string? CandidateUrl { get; init; }

    /// <summary>
    /// Pre-extracted source product features (if available from the primary matcher).
    /// </summary>
    public ProductFeatures? SourceFeatures { get; init; }

    /// <summary>
    /// Pre-extracted candidate product features (if available).
    /// </summary>
    public ProductFeatures? CandidateFeatures { get; init; }

    /// <summary>
    /// Product category: Mobile, Headphone, Smartwatch, Cover, ScreenProtector.
    /// If null, auto-detection will be attempted from the titles.
    /// </summary>
    public string? Category { get; init; }

    /// <summary>
    /// Confidence score from the primary matcher (0-10).
    /// </summary>
    public double PrimaryMatcherScore { get; init; }
}

/// <summary>
/// Result of secondary match validation.
/// </summary>
public sealed record MatchValidationResult
{
    /// <summary>
    /// Whether the match is approved by GapGPT.
    /// </summary>
    public bool IsApproved { get; init; }

    /// <summary>
    /// Confidence score from GapGPT (0-100).
    /// </summary>
    public double Confidence { get; init; }

    /// <summary>
    /// Human-readable reason for the decision.
    /// </summary>
    public string? Reason { get; init; }

    /// <summary>
    /// List of fields that were found to be mismatched.
    /// </summary>
    public IReadOnlyList<string> MismatchedFields { get; init; } = [];

    /// <summary>
    /// Time taken for the validation call.
    /// </summary>
    public TimeSpan Elapsed { get; init; }

    /// <summary>
    /// Raw GapGPT response content for debugging.
    /// </summary>
    public string? RawResponse { get; init; }

    /// <summary>
    /// Creates an approved validation result.
    /// </summary>
    public static MatchValidationResult Approved(double confidence, string? reason = null, TimeSpan elapsed = default) => new()
    {
        IsApproved = true,
        Confidence = confidence,
        Reason = reason,
        Elapsed = elapsed
    };

    /// <summary>
    /// Creates a rejected validation result.
    /// </summary>
    public static MatchValidationResult Rejected(
        string reason,
        IEnumerable<string>? mismatchedFields = null,
        double confidence = 0,
        TimeSpan elapsed = default,
        string? rawResponse = null) => new()
    {
        IsApproved = false,
        Confidence = confidence,
        Reason = reason,
        MismatchedFields = mismatchedFields?.ToList() ?? [],
        Elapsed = elapsed,
        RawResponse = rawResponse
    };

    /// <summary>
    /// Creates an error validation result (used when GapGPT fails).
    /// </summary>
    public static MatchValidationResult Error(string error, TimeSpan elapsed = default) => new()
    {
        IsApproved = false,
        Confidence = 0,
        Reason = $"Validation error: {error}",
        Elapsed = elapsed
    };

    /// <summary>
    /// Creates a pass-through result when validation is skipped.
    /// </summary>
    public static MatchValidationResult Skipped(string reason) => new()
    {
        IsApproved = true,
        Confidence = 0,
        Reason = $"Validation skipped: {reason}"
    };
}
