namespace VWare.Crawler.Service.Configuration;

/// <summary>
/// Configuration options for local Ollama LLM integration.
/// Maps to "Ollama" section in appsettings.json.
/// </summary>
public sealed class OllamaOptions
{
    public const string SectionName = "Ollama";

    /// <summary>
    /// Whether Ollama integration is enabled.
    /// </summary>
    public bool Enabled { get; set; } = false;

    /// <summary>
    /// Base URL for Ollama API. Defaults to local installation.
    /// </summary>
    public string BaseUrl { get; set; } = "http://127.0.0.1:11434";

    /// <summary>
    /// Model to use for requests (e.g., "qwen3:8b").
    /// </summary>
    public string Model { get; set; } = "qwen3:8b";

    /// <summary>
    /// Maximum tokens for response generation.
    /// </summary>
    public int MaxTokens { get; set; } = 512;

    /// <summary>
    /// Temperature for response generation (0.0 - 1.0).
    /// Lower values produce more deterministic outputs.
    /// </summary>
    public double Temperature { get; set; } = 0.3;

    /// <summary>
    /// Timeout in seconds for API requests.
    /// </summary>
    public int TimeoutSeconds { get; set; } = 30;

    /// <summary>
    /// Maximum retry attempts for transient failures.
    /// </summary>
    public int MaxRetries { get; set; } = 2;

    /// <summary>
    /// Number of consecutive failures before circuit breaker opens.
    /// </summary>
    public int CircuitBreakerThreshold { get; set; } = 5;

    /// <summary>
    /// Duration in seconds the circuit breaker stays open before half-open.
    /// </summary>
    public int CircuitBreakerDurationSeconds { get; set; } = 30;

    /// <summary>
    /// When true, full prompts and responses are logged for debugging.
    /// WARNING: May contain sensitive data. Only enable in dev/debug environments.
    /// </summary>
    public bool DebugPrompts { get; set; } = false;
}
