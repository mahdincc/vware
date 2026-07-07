namespace VWare.Crawler.Service.Core.Enrichment;

/// <summary>
/// Base class for all LLM enrichment requests.
/// </summary>
public abstract record EnrichmentRequest
{
    /// <summary>
    /// Correlation ID for tracing this request through the system.
    /// </summary>
    public required string CorrelationId { get; init; }

    /// <summary>
    /// When the request was added to the queue.
    /// </summary>
    public DateTimeOffset EnqueuedAtUtc { get; init; } = DateTimeOffset.UtcNow;

    /// <summary>
    /// Type of enrichment for routing to handlers.
    /// </summary>
    public abstract EnrichmentType Type { get; }
}

/// <summary>
/// Types of enrichment requests supported.
/// </summary>
public enum EnrichmentType
{
    MatchExplanation,
    ErrorTriage,
    QaEnrichment,
    PersianNormalization
}

/// <summary>
/// Request to explain a match/mismatch result in human-readable form.
/// </summary>
public sealed record MatchExplanationRequest : EnrichmentRequest
{
    public override EnrichmentType Type => EnrichmentType.MatchExplanation;

    /// <summary>
    /// Source product features.
    /// </summary>
    public required ProductFeaturesDto SourceFeatures { get; init; }

    /// <summary>
    /// Candidate product features.
    /// </summary>
    public required ProductFeaturesDto CandidateFeatures { get; init; }

    /// <summary>
    /// Match score (0-10).
    /// </summary>
    public required double Score { get; init; }

    /// <summary>
    /// Whether the match passed hard checks.
    /// </summary>
    public required bool PassesHardChecks { get; init; }

    /// <summary>
    /// List of rejection/adjustment reasons.
    /// </summary>
    public IReadOnlyList<string> RejectionReasons { get; init; } = [];

    /// <summary>
    /// Optional callback when enrichment completes.
    /// </summary>
    public Action<MatchExplanationResult>? OnCompleted { get; init; }
}

/// <summary>
/// Request to classify and triage a crawl error.
/// </summary>
public sealed record ErrorTriageRequest : EnrichmentRequest
{
    public override EnrichmentType Type => EnrichmentType.ErrorTriage;

    /// <summary>
    /// Type of error (e.g., HttpRequestException, Timeout).
    /// </summary>
    public required string ErrorType { get; init; }

    /// <summary>
    /// HTTP status code if applicable.
    /// </summary>
    public int? HttpStatus { get; init; }

    /// <summary>
    /// Error message text.
    /// </summary>
    public required string ErrorMessage { get; init; }

    /// <summary>
    /// Shop where error occurred.
    /// </summary>
    public required string Shop { get; init; }

    /// <summary>
    /// URL that was being crawled.
    /// </summary>
    public required string Url { get; init; }

    /// <summary>
    /// Current attempt number.
    /// </summary>
    public required int AttemptNo { get; init; }

    /// <summary>
    /// Maximum attempts configured.
    /// </summary>
    public required int MaxAttempts { get; init; }

    /// <summary>
    /// Request duration in milliseconds.
    /// </summary>
    public long? DurationMs { get; init; }

    /// <summary>
    /// Optional callback when enrichment completes.
    /// </summary>
    public Action<ErrorTriageResult>? OnCompleted { get; init; }
}

/// <summary>
/// Request to enrich a QA record with a summary.
/// </summary>
public sealed record QaEnrichmentRequest : EnrichmentRequest
{
    public override EnrichmentType Type => EnrichmentType.QaEnrichment;

    /// <summary>
    /// Product title.
    /// </summary>
    public required string Title { get; init; }

    /// <summary>
    /// Shop name.
    /// </summary>
    public required string Shop { get; init; }

    /// <summary>
    /// Crawl outcome (OK, Failed, Timeout, etc.).
    /// </summary>
    public required string Outcome { get; init; }

    /// <summary>
    /// Error type if failed.
    /// </summary>
    public string? ErrorType { get; init; }

    /// <summary>
    /// HTTP status if applicable.
    /// </summary>
    public int? HttpStatus { get; init; }

    /// <summary>
    /// Additional notes.
    /// </summary>
    public string? Notes { get; init; }

    /// <summary>
    /// Optional callback when enrichment completes.
    /// </summary>
    public Action<QaEnrichmentResult>? OnCompleted { get; init; }
}

/// <summary>
/// Request to normalize a Persian/mixed product title.
/// </summary>
public sealed record PersianNormalizationRequest : EnrichmentRequest
{
    public override EnrichmentType Type => EnrichmentType.PersianNormalization;

    /// <summary>
    /// Original title (may contain Persian text and digits).
    /// </summary>
    public required string Title { get; init; }

    /// <summary>
    /// Known brand names for matching.
    /// </summary>
    public IReadOnlyList<string> KnownBrands { get; init; } = [];

    /// <summary>
    /// Known model names for matching.
    /// </summary>
    public IReadOnlyList<string> KnownModels { get; init; } = [];

    /// <summary>
    /// Optional callback when enrichment completes.
    /// </summary>
    public Action<PersianNormalizationResult>? OnCompleted { get; init; }
}

/// <summary>
/// Lightweight DTO for product features (avoids coupling to full ProductFeatures).
/// </summary>
public sealed record ProductFeaturesDto
{
    public string? Title { get; init; }
    public string? Brand { get; init; }
    public string? Model { get; init; }
    public int? StorageGb { get; init; }
    public int? RamGb { get; init; }
    public string? Network { get; init; }
    public IReadOnlyList<string> Variants { get; init; } = [];
}
