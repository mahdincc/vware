namespace VWare.Crawler.Service.Configuration;

/// <summary>
/// Configuration options for GapGPT API integration.
/// GapGPT is an OpenAI-compatible API proxy supporting Claude and GPT models.
/// Maps to "GapGpt" section in appsettings.json.
/// </summary>
public sealed class GapGptOptions
{
    public const string SectionName = "GapGpt";

    /// <summary>
    /// Whether GapGPT integration is enabled.
    /// </summary>
    public bool Enabled { get; set; } = false;

    /// <summary>
    /// Primary API base URL.
    /// </summary>
    public string PrimaryBaseUrl { get; set; } = "https://api.gapgpt.app/v1";

    /// <summary>
    /// Fallback/CDN API base URL used when primary fails.
    /// </summary>
    public string FallbackBaseUrl { get; set; } = "https://api.gapapi.com/v1";

    /// <summary>
    /// API key. Can also be set via GAPGPT_API_KEY environment variable.
    /// Environment variable takes precedence if set.
    /// </summary>
    public string ApiKey { get; set; } = string.Empty;

    /// <summary>
    /// Default model to use for requests.
    /// Options: claude-sonnet-4-20250514, claude-opus-4-5-20251101, claude-3-5-haiku-20241022, gpt-4o, gpt-4.1, gpt-5-mini
    /// </summary>
    public string Model { get; set; } = "claude-sonnet-4-20250514";

    /// <summary>
    /// Maximum tokens for response generation.
    /// </summary>
    public int MaxTokens { get; set; } = 2048;

    /// <summary>
    /// Temperature for response generation (0.0 - 2.0).
    /// Lower values produce more deterministic outputs.
    /// </summary>
    public double Temperature { get; set; } = 0.3;

    /// <summary>
    /// Timeout in seconds for API requests.
    /// </summary>
    public int TimeoutSeconds { get; set; } = 120;

    /// <summary>
    /// Maximum retry attempts per URL before switching to fallback.
    /// </summary>
    public int MaxRetriesPerUrl { get; set; } = 2;

    /// <summary>
    /// Base delay in milliseconds for exponential backoff.
    /// </summary>
    public int RetryBaseDelayMs { get; set; } = 500;

    /// <summary>
    /// Maximum delay in milliseconds for exponential backoff.
    /// </summary>
    public int RetryMaxDelayMs { get; set; } = 5000;

    /// <summary>
    /// Circuit breaker failure threshold before opening.
    /// </summary>
    public int CircuitBreakerThreshold { get; set; } = 5;

    /// <summary>
    /// Duration in seconds to keep circuit open before half-open test.
    /// </summary>
    public int CircuitBreakerDurationSeconds { get; set; } = 60;

    /// <summary>
    /// Whether to log full prompts (for debugging only - may expose sensitive data).
    /// </summary>
    public bool DebugPrompts { get; set; } = false;

    /// <summary>
    /// Gets the effective API key, preferring environment variable.
    /// </summary>
    public string GetEffectiveApiKey()
    {
        var envKey = Environment.GetEnvironmentVariable("GAPGPT_API_KEY");
        return !string.IsNullOrEmpty(envKey) ? envKey : ApiKey;
    }
}

/// <summary>
/// Available models on GapGPT with their characteristics.
/// </summary>
public static class GapGptModels
{
    /// <summary>
    /// Claude Sonnet 4 - Best for coding ($3/$15 per 1M tokens)
    /// </summary>
    public const string ClaudeSonnet4 = "claude-sonnet-4-20250514";

    /// <summary>
    /// Claude Opus 4.5 - Most powerful ($5/$25 per 1M tokens)
    /// </summary>
    public const string ClaudeOpus45 = "claude-opus-4-5-20251101";

    /// <summary>
    /// Claude 3.5 Haiku - Cheapest Claude ($1/$5 per 1M tokens)
    /// </summary>
    public const string ClaudeHaiku35 = "claude-3-5-haiku-20241022";

    /// <summary>
    /// GPT-4o
    /// </summary>
    public const string Gpt4o = "gpt-4o";

    /// <summary>
    /// GPT-4.1
    /// </summary>
    public const string Gpt41 = "gpt-4.1";

    /// <summary>
    /// GPT-5 Mini
    /// </summary>
    public const string Gpt5Mini = "gpt-5-mini";
}
