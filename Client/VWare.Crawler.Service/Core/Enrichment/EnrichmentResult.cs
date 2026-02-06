namespace VWare.Crawler.Service.Core.Enrichment;

/// <summary>
/// Base class for all LLM enrichment results.
/// </summary>
public abstract record EnrichmentResult
{
    /// <summary>
    /// Correlation ID matching the request.
    /// </summary>
    public required string CorrelationId { get; init; }

    /// <summary>
    /// Whether the enrichment succeeded.
    /// </summary>
    public required bool Success { get; init; }

    /// <summary>
    /// Error message if failed.
    /// </summary>
    public string? Error { get; init; }

    /// <summary>
    /// Time taken for LLM call in milliseconds.
    /// </summary>
    public long LatencyMs { get; init; }

    /// <summary>
    /// Whether this result came from fallback/default logic.
    /// </summary>
    public bool IsFallback { get; init; }
}

/// <summary>
/// Result of match explanation enrichment.
/// </summary>
public sealed record MatchExplanationResult : EnrichmentResult
{
    /// <summary>
    /// Human-readable explanation of the match result (may be Persian).
    /// </summary>
    public string? Explanation { get; init; }

    /// <summary>
    /// Confidence level of the explanation.
    /// </summary>
    public string? Confidence { get; init; }

    /// <summary>
    /// Key factors that influenced the match decision.
    /// </summary>
    public IReadOnlyList<string> KeyFactors { get; init; } = [];

    public static MatchExplanationResult Failed(string correlationId, string error) =>
        new()
        {
            CorrelationId = correlationId,
            Success = false,
            Error = error
        };

    public static MatchExplanationResult Fallback(string correlationId, string explanation) =>
        new()
        {
            CorrelationId = correlationId,
            Success = true,
            IsFallback = true,
            Explanation = explanation,
            Confidence = "low"
        };
}

/// <summary>
/// Result of error triage classification.
/// </summary>
public sealed record ErrorTriageResult : EnrichmentResult
{
    /// <summary>
    /// Error category (rate_limiting, network_error, parse_failure, blocked, timeout, server_error, unknown).
    /// </summary>
    public string? Category { get; init; }

    /// <summary>
    /// Severity level.
    /// </summary>
    public string? Severity { get; init; }

    /// <summary>
    /// Suggested action to resolve the error.
    /// </summary>
    public string? SuggestedAction { get; init; }

    /// <summary>
    /// Whether the error is likely transient and will resolve with retry.
    /// </summary>
    public bool? IsTransient { get; init; }

    public static ErrorTriageResult Failed(string correlationId, string error) =>
        new()
        {
            CorrelationId = correlationId,
            Success = false,
            Error = error
        };

    public static ErrorTriageResult Fallback(string correlationId, string category, string severity) =>
        new()
        {
            CorrelationId = correlationId,
            Success = true,
            IsFallback = true,
            Category = category,
            Severity = severity,
            SuggestedAction = "Manual investigation required",
            IsTransient = null
        };
}

/// <summary>
/// Result of QA record enrichment.
/// </summary>
public sealed record QaEnrichmentResult : EnrichmentResult
{
    /// <summary>
    /// One-sentence summary of the QA record.
    /// </summary>
    public string? Summary { get; init; }

    /// <summary>
    /// Whether this record requires action.
    /// </summary>
    public bool? ActionRequired { get; init; }

    /// <summary>
    /// Category of the record.
    /// </summary>
    public string? Category { get; init; }

    public static QaEnrichmentResult Failed(string correlationId, string error) =>
        new()
        {
            CorrelationId = correlationId,
            Success = false,
            Error = error
        };

    public static QaEnrichmentResult Fallback(string correlationId, string category) =>
        new()
        {
            CorrelationId = correlationId,
            Success = true,
            IsFallback = true,
            Summary = null,
            Category = category,
            ActionRequired = false
        };
}

/// <summary>
/// Result of Persian title normalization.
/// </summary>
public sealed record PersianNormalizationResult : EnrichmentResult
{
    /// <summary>
    /// Normalized title with Persian digits converted to English.
    /// </summary>
    public string? NormalizedTitle { get; init; }

    /// <summary>
    /// Extracted brand name.
    /// </summary>
    public string? ExtractedBrand { get; init; }

    /// <summary>
    /// Extracted model name.
    /// </summary>
    public string? ExtractedModel { get; init; }

    /// <summary>
    /// Confidence score (0.0 - 1.0).
    /// </summary>
    public double? Confidence { get; init; }

    public static PersianNormalizationResult Failed(string correlationId, string error) =>
        new()
        {
            CorrelationId = correlationId,
            Success = false,
            Error = error
        };

    public static PersianNormalizationResult Fallback(string correlationId, string originalTitle) =>
        new()
        {
            CorrelationId = correlationId,
            Success = true,
            IsFallback = true,
            NormalizedTitle = originalTitle,
            Confidence = 0.0
        };
}
