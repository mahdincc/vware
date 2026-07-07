using System.Diagnostics;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using VWare.Crawler.Service.Configuration;
using VWare.Crawler.Service.Core.AI.Ollama;

namespace VWare.Crawler.Service.Core.AI;

/// <summary>
/// Ollama client implementation with circuit breaker and graceful degradation.
/// Uses local Ollama instance for non-critical LLM enrichment tasks.
/// </summary>
public sealed class OllamaClient : IOllamaClient
{
    private readonly HttpClient _httpClient;
    private readonly OllamaOptions _options;
    private readonly ILogger<OllamaClient> _logger;
    private readonly object _circuitLock = new();

    // Circuit breaker state
    private CircuitState _circuitState = CircuitState.Closed;
    private int _consecutiveFailures;
    private DateTimeOffset _circuitOpenedAt;

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNameCaseInsensitive = true,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase
    };

    public OllamaClient(
        IHttpClientFactory httpClientFactory,
        IOptions<OllamaOptions> options,
        ILogger<OllamaClient> logger)
    {
        _httpClient = httpClientFactory.CreateClient("OllamaClient");
        _options = options.Value;
        _logger = logger;

        if (_options.Enabled)
        {
            _logger.LogInformation(
                "Ollama client initialized baseUrl={BaseUrl} model={Model}",
                _options.BaseUrl, _options.Model);
        }
        else
        {
            _logger.LogWarning("Ollama client is disabled");
        }
    }

    public bool IsConfigured => _options.Enabled;

    public bool IsAvailable
    {
        get
        {
            if (!IsConfigured) return false;

            lock (_circuitLock)
            {
                return _circuitState switch
                {
                    CircuitState.Closed => true,
                    CircuitState.HalfOpen => true,
                    CircuitState.Open => ShouldAttemptReset(),
                    _ => false
                };
            }
        }
    }

    public CircuitState CircuitState
    {
        get
        {
            lock (_circuitLock)
            {
                // Transition from Open to HalfOpen if enough time has passed
                if (_circuitState == CircuitState.Open && ShouldAttemptReset())
                {
                    _circuitState = CircuitState.HalfOpen;
                    _logger.LogInformation("Ollama circuit breaker transitioning to HalfOpen");
                }
                return _circuitState;
            }
        }
    }

    public async Task<string> SendChatAsync(
        string prompt,
        CancellationToken cancellationToken = default)
    {
        return await SendChatAsync(prompt, null, null, cancellationToken);
    }

    public async Task<string> SendChatAsync(
        string prompt,
        double? temperature,
        int? maxTokens,
        CancellationToken cancellationToken = default)
    {
        var response = await SendChatWithMetadataAsync(prompt, temperature, maxTokens, cancellationToken);

        var content = response.GetContent();
        if (string.IsNullOrEmpty(content))
        {
            throw new InvalidOperationException("Empty response from Ollama");
        }

        return content;
    }

    public async Task<OllamaChatResponse> SendChatWithMetadataAsync(
        string prompt,
        CancellationToken cancellationToken = default)
    {
        return await SendChatWithMetadataAsync(prompt, null, null, cancellationToken);
    }

    private async Task<OllamaChatResponse> SendChatWithMetadataAsync(
        string prompt,
        double? temperature,
        int? maxTokens,
        CancellationToken cancellationToken)
    {
        EnsureAvailable();

        var request = OllamaChatRequest.Create(
            _options.Model,
            prompt,
            temperature ?? _options.Temperature,
            maxTokens ?? _options.MaxTokens);

        var sw = Stopwatch.StartNew();
        var correlationId = Activity.Current?.Id ?? Guid.NewGuid().ToString("N")[..8];

        try
        {
            if (_options.DebugPrompts)
            {
                _logger.LogDebug(
                    "OllamaSend correlationId={CorrelationId} prompt={Prompt}",
                    correlationId, TruncateForLog(prompt, 500));
            }

            using var cts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            cts.CancelAfter(TimeSpan.FromSeconds(_options.TimeoutSeconds));

            var httpResponse = await _httpClient.PostAsJsonAsync(
                "/api/chat",
                request,
                JsonOptions,
                cts.Token);

            httpResponse.EnsureSuccessStatusCode();

            var response = await httpResponse.Content.ReadFromJsonAsync<OllamaChatResponse>(
                JsonOptions,
                cts.Token);

            if (response is null)
            {
                throw new InvalidOperationException("Failed to deserialize Ollama response");
            }

            sw.Stop();
            RecordSuccess();

            _logger.LogInformation(
                "OllamaComplete correlationId={CorrelationId} latencyMs={LatencyMs} tokensIn={TokensIn} tokensOut={TokensOut}",
                correlationId, sw.ElapsedMilliseconds, response.PromptEvalCount, response.EvalCount);

            if (_options.DebugPrompts)
            {
                _logger.LogDebug(
                    "OllamaResponse correlationId={CorrelationId} content={Content}",
                    correlationId, TruncateForLog(response.GetContent() ?? "", 500));
            }

            return response;
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            sw.Stop();
            RecordFailure();
            _logger.LogWarning(
                "OllamaTimeout correlationId={CorrelationId} timeoutSec={TimeoutSeconds} latencyMs={LatencyMs}",
                correlationId, _options.TimeoutSeconds, sw.ElapsedMilliseconds);
            throw new OllamaTimeoutException(_options.TimeoutSeconds);
        }
        catch (HttpRequestException ex)
        {
            sw.Stop();
            RecordFailure();
            _logger.LogWarning(ex,
                "OllamaHttpError correlationId={CorrelationId} latencyMs={LatencyMs} error={Error}",
                correlationId, sw.ElapsedMilliseconds, ex.Message);
            throw new OllamaUnavailableException($"HTTP error: {ex.Message}", _circuitState, ex);
        }
        catch (JsonException ex)
        {
            sw.Stop();
            // Don't count JSON parse errors as circuit breaker failures
            _logger.LogWarning(ex,
                "OllamaParseError correlationId={CorrelationId} latencyMs={LatencyMs}",
                correlationId, sw.ElapsedMilliseconds);
            throw;
        }
    }

    public async Task<OllamaHealthStatus> HealthCheckAsync(CancellationToken cancellationToken = default)
    {
        var sw = Stopwatch.StartNew();

        try
        {
            using var cts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            cts.CancelAfter(TimeSpan.FromSeconds(5));

            // Check /api/tags to verify model availability
            var response = await _httpClient.GetFromJsonAsync<OllamaModelsResponse>(
                "/api/tags",
                JsonOptions,
                cts.Token);

            sw.Stop();

            var models = response?.Models.Select(m => m.Name).ToList() ?? [];
            var hasModel = models.Contains(_options.Model);

            if (!hasModel)
            {
                _logger.LogWarning(
                    "OllamaHealthCheck model={Model} available=false availableModels={Models}",
                    _options.Model, string.Join(", ", models));

                return new OllamaHealthStatus
                {
                    IsHealthy = false,
                    Error = $"Model '{_options.Model}' not found. Available: {string.Join(", ", models)}",
                    LatencyMs = sw.ElapsedMilliseconds,
                    AvailableModels = models
                };
            }

            _logger.LogDebug(
                "OllamaHealthCheck healthy=true latencyMs={LatencyMs} model={Model}",
                sw.ElapsedMilliseconds, _options.Model);

            return new OllamaHealthStatus
            {
                IsHealthy = true,
                LatencyMs = sw.ElapsedMilliseconds,
                AvailableModels = models
            };
        }
        catch (Exception ex)
        {
            sw.Stop();
            _logger.LogWarning(ex,
                "OllamaHealthCheck healthy=false latencyMs={LatencyMs} error={Error}",
                sw.ElapsedMilliseconds, ex.Message);

            return OllamaHealthStatus.Unhealthy(ex.Message, sw.ElapsedMilliseconds);
        }
    }

    public void ResetCircuitBreaker()
    {
        lock (_circuitLock)
        {
            _circuitState = CircuitState.Closed;
            _consecutiveFailures = 0;
            _logger.LogInformation("Ollama circuit breaker manually reset");
        }
    }

    private void EnsureAvailable()
    {
        if (!IsConfigured)
        {
            throw new OllamaUnavailableException("Ollama is not configured", CircuitState.Closed);
        }

        lock (_circuitLock)
        {
            if (_circuitState == CircuitState.Open)
            {
                if (ShouldAttemptReset())
                {
                    _circuitState = CircuitState.HalfOpen;
                    _logger.LogInformation("Ollama circuit breaker entering HalfOpen state");
                }
                else
                {
                    var remainingMs = (_circuitOpenedAt
                        .AddSeconds(_options.CircuitBreakerDurationSeconds) - DateTimeOffset.UtcNow)
                        .TotalMilliseconds;

                    throw new OllamaUnavailableException(
                        $"Circuit breaker is open. Retry in {remainingMs:F0}ms",
                        CircuitState.Open);
                }
            }
        }
    }

    private void RecordSuccess()
    {
        lock (_circuitLock)
        {
            _consecutiveFailures = 0;

            if (_circuitState == CircuitState.HalfOpen)
            {
                _circuitState = CircuitState.Closed;
                _logger.LogInformation("Ollama circuit breaker closed after successful request");
            }
        }
    }

    private void RecordFailure()
    {
        lock (_circuitLock)
        {
            _consecutiveFailures++;

            if (_circuitState == CircuitState.HalfOpen)
            {
                // Immediately reopen on failure during half-open
                _circuitState = CircuitState.Open;
                _circuitOpenedAt = DateTimeOffset.UtcNow;
                _logger.LogWarning(
                    "Ollama circuit breaker reopened after HalfOpen failure");
            }
            else if (_consecutiveFailures >= _options.CircuitBreakerThreshold)
            {
                _circuitState = CircuitState.Open;
                _circuitOpenedAt = DateTimeOffset.UtcNow;
                _logger.LogWarning(
                    "Ollama circuit breaker opened after {Failures} consecutive failures",
                    _consecutiveFailures);
            }
        }
    }

    private bool ShouldAttemptReset()
    {
        var elapsed = DateTimeOffset.UtcNow - _circuitOpenedAt;
        return elapsed.TotalSeconds >= _options.CircuitBreakerDurationSeconds;
    }

    private static string TruncateForLog(string text, int maxLength)
    {
        if (string.IsNullOrEmpty(text)) return text;
        return text.Length <= maxLength
            ? text
            : text[..maxLength] + "...";
    }
}
