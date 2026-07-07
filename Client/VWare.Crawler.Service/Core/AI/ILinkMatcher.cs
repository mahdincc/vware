using Domains.Enums;

namespace VWare.Crawler.Service.Core.AI;

/// <summary>
/// Interface for AI-powered product link matching across shops.
/// </summary>
public interface ILinkMatcher
{
    /// <summary>
    /// Finds matching product links on a target shop for a source product.
    /// </summary>
    /// <param name="request">Link match request with source product details.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>Link match result with best candidates.</returns>
    Task<LinkMatchResult> FindMatchingLinksAsync(
        LinkMatchRequest request,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Validates if a candidate URL matches the source product.
    /// </summary>
    /// <param name="sourceFeatures">Source product features.</param>
    /// <param name="candidateUrl">Candidate URL to validate.</param>
    /// <param name="candidateHtml">HTML content of candidate page.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>Validation result with match score.</returns>
    Task<LinkValidationResult> ValidateCandidateAsync(
        ProductFeatures sourceFeatures,
        string candidateUrl,
        string candidateHtml,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Checks if the link matcher is available.
    /// </summary>
    bool IsAvailable { get; }
}

/// <summary>
/// Request for finding matching product links.
/// </summary>
public sealed record LinkMatchRequest
{
    /// <summary>
    /// Source product title.
    /// </summary>
    public required string SourceTitle { get; init; }

    /// <summary>
    /// Source product URL.
    /// </summary>
    public string? SourceUrl { get; init; }

    /// <summary>
    /// Pre-extracted source product features.
    /// </summary>
    public ProductFeatures? SourceFeatures { get; init; }

    /// <summary>
    /// Source product metadata (attributes, specs).
    /// </summary>
    public IDictionary<string, string>? SourceMetadata { get; init; }

    /// <summary>
    /// Target shop to find matching links on.
    /// </summary>
    public required Shop TargetShop { get; init; }

    /// <summary>
    /// Optional list of candidate URLs to evaluate.
    /// If not provided, the matcher will search for candidates.
    /// </summary>
    public IReadOnlyList<string>? CandidateUrls { get; init; }

    /// <summary>
    /// Maximum number of candidates to return.
    /// </summary>
    public int MaxCandidates { get; init; } = 5;

    /// <summary>
    /// Minimum confidence score required (0-10).
    /// </summary>
    public double MinConfidence { get; init; } = 7.0;

    /// <summary>
    /// Row index in the source sheet (for logging/correlation).
    /// </summary>
    public int? RowIndex { get; init; }
}

/// <summary>
/// Result of link matching operation.
/// </summary>
public sealed record LinkMatchResult
{
    /// <summary>
    /// Whether a matching link was found.
    /// </summary>
    public bool Success { get; init; }

    /// <summary>
    /// Best matching URL if found.
    /// </summary>
    public string? BestMatchUrl { get; init; }

    /// <summary>
    /// Confidence score of best match (0-10).
    /// </summary>
    public double BestMatchScore { get; init; }

    /// <summary>
    /// Status of the matching operation.
    /// </summary>
    public LinkMatchStatus Status { get; init; }

    /// <summary>
    /// All evaluated candidates with scores.
    /// </summary>
    public IReadOnlyList<LinkCandidate> Candidates { get; init; } = [];

    /// <summary>
    /// Extracted features from source product.
    /// </summary>
    public ProductFeatures? SourceFeatures { get; init; }

    /// <summary>
    /// Search queries used for finding candidates.
    /// </summary>
    public IReadOnlyList<string> SearchQueries { get; init; } = [];

    /// <summary>
    /// Debug information for troubleshooting.
    /// </summary>
    public string? DebugInfo { get; init; }

    /// <summary>
    /// Time taken for the matching operation.
    /// </summary>
    public TimeSpan Elapsed { get; init; }

    /// <summary>
    /// Creates a successful result.
    /// </summary>
    public static LinkMatchResult Found(
        string url,
        double score,
        IReadOnlyList<LinkCandidate> candidates,
        ProductFeatures? features = null,
        IReadOnlyList<string>? queries = null) => new()
    {
        Success = true,
        BestMatchUrl = url,
        BestMatchScore = score,
        Status = LinkMatchStatus.Matched,
        Candidates = candidates,
        SourceFeatures = features,
        SearchQueries = queries ?? []
    };

    /// <summary>
    /// Creates a no-match result.
    /// </summary>
    public static LinkMatchResult NoMatch(
        LinkMatchStatus status,
        IReadOnlyList<LinkCandidate>? candidates = null,
        string? debugInfo = null) => new()
    {
        Success = false,
        Status = status,
        Candidates = candidates ?? [],
        DebugInfo = debugInfo
    };
}

/// <summary>
/// Status of link matching operation.
/// </summary>
public enum LinkMatchStatus
{
    /// <summary>Matching link found.</summary>
    Matched,

    /// <summary>No matching candidates found.</summary>
    NoMatch,

    /// <summary>Candidates found but below confidence threshold.</summary>
    LowConfidence,

    /// <summary>Search returned no results.</summary>
    NoSearchResults,

    /// <summary>Source product features could not be extracted.</summary>
    ExtractionFailed,

    /// <summary>Target shop blocked or rate limited.</summary>
    Blocked,

    /// <summary>Error during matching operation.</summary>
    Error,

    /// <summary>AI service unavailable.</summary>
    ServiceUnavailable
}

/// <summary>
/// A candidate link with match score.
/// </summary>
public sealed record LinkCandidate
{
    /// <summary>
    /// Candidate URL.
    /// </summary>
    public required string Url { get; init; }

    /// <summary>
    /// Candidate page title.
    /// </summary>
    public string? Title { get; init; }

    /// <summary>
    /// Match score (0-10).
    /// </summary>
    public double Score { get; init; }

    /// <summary>
    /// Whether the candidate passes hard rejection checks.
    /// </summary>
    public bool PassesHardChecks { get; init; }

    /// <summary>
    /// Extracted features from candidate.
    /// </summary>
    public ProductFeatures? Features { get; init; }

    /// <summary>
    /// Reasons for score adjustments.
    /// </summary>
    public IReadOnlyList<string> Reasons { get; init; } = [];

    /// <summary>
    /// How this candidate was discovered (search, sitemap, etc.).
    /// </summary>
    public string? DiscoveryMethod { get; init; }
}

/// <summary>
/// Result of validating a candidate URL.
/// </summary>
public sealed record LinkValidationResult
{
    /// <summary>
    /// Whether the candidate is a valid match.
    /// </summary>
    public bool IsValid { get; init; }

    /// <summary>
    /// Match score (0-10).
    /// </summary>
    public double Score { get; init; }

    /// <summary>
    /// Extracted features from candidate.
    /// </summary>
    public ProductFeatures? CandidateFeatures { get; init; }

    /// <summary>
    /// Detailed match result.
    /// </summary>
    public FeatureMatchResult? MatchResult { get; init; }

    /// <summary>
    /// Reasons for the validation result.
    /// </summary>
    public IReadOnlyList<string> Reasons { get; init; } = [];
}
