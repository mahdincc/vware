namespace VWare.Crawler.Service.Configuration;

/// <summary>
/// Configuration options for Claude AI integration.
/// Maps to "Claude" section in appsettings.json.
/// </summary>
public sealed class ClaudeOptions
{
    public const string SectionName = "Claude";

    /// <summary>
    /// Anthropic API key. Can also be set via ANTHROPIC_API_KEY environment variable.
    /// </summary>
    public string ApiKey { get; set; } = string.Empty;

    /// <summary>
    /// Model to use for requests. Defaults to Claude Sonnet.
    /// </summary>
    public string Model { get; set; } = "claude-sonnet-4-5-20250929";

    /// <summary>
    /// Maximum tokens for response generation.
    /// </summary>
    public int MaxTokens { get; set; } = 1024;

    /// <summary>
    /// Whether Claude AI features are enabled.
    /// </summary>
    public bool Enabled { get; set; } = false;

    /// <summary>
    /// Temperature for response generation (0.0 - 1.0).
    /// Lower values produce more deterministic outputs.
    /// </summary>
    public double Temperature { get; set; } = 0.3;

    /// <summary>
    /// Timeout in seconds for API requests.
    /// </summary>
    public int TimeoutSeconds { get; set; } = 60;

    /// <summary>
    /// Maximum retry attempts for transient failures.
    /// </summary>
    public int MaxRetries { get; set; } = 2;

    /// <summary>
    /// Minimum confidence score (0-10) required to accept a link match.
    /// </summary>
    public double MinMatchConfidence { get; set; } = 7.0;

    /// <summary>
    /// Maximum number of candidate links to evaluate per product.
    /// </summary>
    public int MaxCandidatesPerProduct { get; set; } = 5;
}
