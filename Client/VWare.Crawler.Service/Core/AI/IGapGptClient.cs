using VWare.Crawler.Service.Core.AI.GapGpt;

namespace VWare.Crawler.Service.Core.AI;

/// <summary>
/// Client interface for GapGPT API integration.
/// GapGPT is an OpenAI-compatible API proxy supporting Claude and GPT models.
/// Features automatic fallback between primary and CDN URLs.
/// </summary>
public interface IGapGptClient
{
    /// <summary>
    /// Whether the GapGPT service is configured (Enabled=true and API key present).
    /// </summary>
    bool IsConfigured { get; }

    /// <summary>
    /// Whether the circuit breaker is currently allowing requests.
    /// </summary>
    bool IsAvailable { get; }

    /// <summary>
    /// Current state of the circuit breaker.
    /// </summary>
    CircuitState CircuitState { get; }

    /// <summary>
    /// Send a chat completion request with automatic fallback.
    /// </summary>
    /// <param name="prompt">The user prompt to send.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>The response content.</returns>
    Task<string> SendChatAsync(
        string prompt,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Send a chat completion request with custom options.
    /// </summary>
    /// <param name="prompt">The user prompt to send.</param>
    /// <param name="model">Model to use (overrides config).</param>
    /// <param name="temperature">Temperature for sampling (overrides config).</param>
    /// <param name="maxTokens">Max tokens to generate (overrides config).</param>
    /// <param name="jsonMode">Request JSON output format.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>The response content.</returns>
    Task<string> SendChatAsync(
        string prompt,
        string? model = null,
        double? temperature = null,
        int? maxTokens = null,
        bool jsonMode = false,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Send a chat completion request with system prompt.
    /// </summary>
    /// <param name="systemPrompt">System instructions.</param>
    /// <param name="userPrompt">User message.</param>
    /// <param name="model">Model to use (overrides config).</param>
    /// <param name="temperature">Temperature for sampling (overrides config).</param>
    /// <param name="maxTokens">Max tokens to generate (overrides config).</param>
    /// <param name="jsonMode">Request JSON output format.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>The response content.</returns>
    Task<string> SendChatWithSystemAsync(
        string systemPrompt,
        string userPrompt,
        string? model = null,
        double? temperature = null,
        int? maxTokens = null,
        bool jsonMode = false,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Send a chat request and get the full result with metadata.
    /// </summary>
    /// <param name="prompt">The user prompt to send.</param>
    /// <param name="model">Model to use (overrides config).</param>
    /// <param name="temperature">Temperature for sampling (overrides config).</param>
    /// <param name="maxTokens">Max tokens to generate (overrides config).</param>
    /// <param name="jsonMode">Request JSON output format.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>Full result including metadata and usage stats.</returns>
    Task<GapGptResult> SendChatWithMetadataAsync(
        string prompt,
        string? model = null,
        double? temperature = null,
        int? maxTokens = null,
        bool jsonMode = false,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Check if the GapGPT service is reachable.
    /// Tests primary URL first, then fallback.
    /// </summary>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>True if either URL is reachable.</returns>
    Task<bool> HealthCheckAsync(CancellationToken cancellationToken = default);

    /// <summary>
    /// Force reset the circuit breaker (for testing/recovery).
    /// </summary>
    void ResetCircuitBreaker();
}

/// <summary>
/// Exception thrown when GapGPT service is unavailable.
/// </summary>
public class GapGptUnavailableException : Exception
{
    public CircuitState CircuitState { get; }
    public bool TriedFallback { get; }

    public GapGptUnavailableException(string message, CircuitState state, bool triedFallback = false)
        : base(message)
    {
        CircuitState = state;
        TriedFallback = triedFallback;
    }

    public GapGptUnavailableException(string message, CircuitState state, bool triedFallback, Exception inner)
        : base(message, inner)
    {
        CircuitState = state;
        TriedFallback = triedFallback;
    }
}

/// <summary>
/// Exception thrown when GapGPT request times out.
/// </summary>
public class GapGptTimeoutException : Exception
{
    public int TimeoutSeconds { get; }
    public bool TriedFallback { get; }

    public GapGptTimeoutException(int timeoutSeconds, bool triedFallback = false)
        : base($"GapGPT request timed out after {timeoutSeconds} seconds")
    {
        TimeoutSeconds = timeoutSeconds;
        TriedFallback = triedFallback;
    }
}

/// <summary>
/// Exception thrown when GapGPT returns an API error.
/// </summary>
public class GapGptApiException : Exception
{
    public string ErrorType { get; }
    public string? ErrorCode { get; }
    public int? HttpStatusCode { get; }

    public GapGptApiException(string message, string errorType, string? errorCode = null, int? httpStatusCode = null)
        : base(message)
    {
        ErrorType = errorType;
        ErrorCode = errorCode;
        HttpStatusCode = httpStatusCode;
    }
}
