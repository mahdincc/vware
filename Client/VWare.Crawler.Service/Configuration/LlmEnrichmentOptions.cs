namespace VWare.Crawler.Service.Configuration;

/// <summary>
/// Configuration options for LLM-based enrichment pipeline.
/// Maps to "LlmEnrichment" section in appsettings.json.
/// </summary>
public sealed class LlmEnrichmentOptions
{
    public const string SectionName = "LlmEnrichment";

    /// <summary>
    /// Master switch for LLM enrichment features.
    /// </summary>
    public bool Enabled { get; set; } = false;

    /// <summary>
    /// Maximum number of pending enrichment requests in queue.
    /// Requests are dropped if queue is full (graceful degradation).
    /// </summary>
    public int QueueCapacity { get; set; } = 1000;

    /// <summary>
    /// Number of requests to process per batch iteration.
    /// </summary>
    public int BatchSize { get; set; } = 10;

    /// <summary>
    /// Interval in milliseconds between processing iterations.
    /// </summary>
    public int ProcessingIntervalMs { get; set; } = 100;

    /// <summary>
    /// Maximum concurrent LLM requests allowed.
    /// Keep low to avoid overloading local Ollama instance.
    /// </summary>
    public int MaxConcurrentRequests { get; set; } = 3;

    /// <summary>
    /// Enable match explanation generation for QA.
    /// </summary>
    public bool EnableMatchExplanation { get; set; } = true;

    /// <summary>
    /// Enable automatic error triage classification.
    /// </summary>
    public bool EnableErrorTriage { get; set; } = true;

    /// <summary>
    /// Enable QA record enrichment with summaries.
    /// </summary>
    public bool EnableQaEnrichment { get; set; } = true;

    /// <summary>
    /// Percentage of requests to log with full prompt/response (0.0 - 1.0).
    /// Defaults to 1% to avoid log bloat.
    /// </summary>
    public double DebugSampleRate { get; set; } = 0.01;
}
