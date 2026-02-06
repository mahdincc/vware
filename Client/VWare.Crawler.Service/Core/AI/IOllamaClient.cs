using VWare.Crawler.Service.Core.AI.Ollama;

namespace VWare.Crawler.Service.Core.AI;

/// <summary>
/// Client interface for local Ollama LLM integration.
/// Provides non-blocking, JSON-only chat completion with circuit breaker protection.
/// </summary>
public interface IOllamaClient
{
    /// <summary>
    /// Whether the Ollama service is configured (Enabled=true in settings).
    /// Does not guarantee the service is actually reachable.
    /// </summary>
    bool IsConfigured { get; }

    /// <summary>
    /// Whether the circuit breaker is currently allowing requests.
    /// Returns false if circuit is open or half-open and failing.
    /// </summary>
    bool IsAvailable { get; }

    /// <summary>
    /// Current state of the circuit breaker.
    /// </summary>
    CircuitState CircuitState { get; }

    /// <summary>
    /// Send a chat completion request to Ollama with default options.
    /// </summary>
    /// <param name="prompt">The user prompt to send. Should request JSON output.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>The response content (JSON string from message.content).</returns>
    /// <exception cref="OllamaUnavailableException">When circuit is open or service unreachable.</exception>
    /// <exception cref="OllamaTimeoutException">When request times out.</exception>
    Task<string> SendChatAsync(
        string prompt,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Send a chat completion request with custom options.
    /// </summary>
    /// <param name="prompt">The user prompt to send.</param>
    /// <param name="temperature">Temperature for sampling (overrides config).</param>
    /// <param name="maxTokens">Max tokens to generate (overrides config).</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>The response content (JSON string from message.content).</returns>
    Task<string> SendChatAsync(
        string prompt,
        double? temperature,
        int? maxTokens,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Send a chat request and get the full response with metadata.
    /// </summary>
    /// <param name="prompt">The user prompt to send.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>Full response including timing and token counts.</returns>
    Task<OllamaChatResponse> SendChatWithMetadataAsync(
        string prompt,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Check if Ollama service is reachable and model is available.
    /// </summary>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>Health status with version and model availability.</returns>
    Task<OllamaHealthStatus> HealthCheckAsync(CancellationToken cancellationToken = default);

    /// <summary>
    /// Force reset the circuit breaker (for testing/recovery).
    /// </summary>
    void ResetCircuitBreaker();
}

/// <summary>
/// Circuit breaker state for Ollama client.
/// </summary>
public enum CircuitState
{
    /// <summary>
    /// Normal operation, requests allowed.
    /// </summary>
    Closed,

    /// <summary>
    /// Too many failures, requests blocked.
    /// </summary>
    Open,

    /// <summary>
    /// Testing if service recovered, limited requests allowed.
    /// </summary>
    HalfOpen
}

/// <summary>
/// Exception thrown when Ollama service is unavailable.
/// </summary>
public class OllamaUnavailableException : Exception
{
    public CircuitState CircuitState { get; }

    public OllamaUnavailableException(string message, CircuitState state)
        : base(message)
    {
        CircuitState = state;
    }

    public OllamaUnavailableException(string message, CircuitState state, Exception inner)
        : base(message, inner)
    {
        CircuitState = state;
    }
}

/// <summary>
/// Exception thrown when Ollama request times out.
/// </summary>
public class OllamaTimeoutException : Exception
{
    public int TimeoutSeconds { get; }

    public OllamaTimeoutException(int timeoutSeconds)
        : base($"Ollama request timed out after {timeoutSeconds} seconds")
    {
        TimeoutSeconds = timeoutSeconds;
    }

    public OllamaTimeoutException(int timeoutSeconds, Exception inner)
        : base($"Ollama request timed out after {timeoutSeconds} seconds", inner)
    {
        TimeoutSeconds = timeoutSeconds;
    }
}
