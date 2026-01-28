using System.Diagnostics;
using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using VWare.Crawler.Service.Configuration;
using VWare.Crawler.Service.Core.AI.GapGpt;

namespace VWare.Crawler.Service.Core.AI;

/// <summary>
/// GapGPT client implementation with automatic fallback between primary and CDN URLs.
/// Includes circuit breaker, retry logic with exponential backoff, and comprehensive logging.
/// </summary>
public sealed class GapGptClient : IGapGptClient
{
    private readonly HttpClient _httpClient;
    private readonly GapGptOptions _options;
    private readonly ILogger<GapGptClient> _logger;
    private readonly object _circuitLock = new();
    private readonly Random _jitterRandom = new();

    // Circuit breaker state
    private CircuitState _circuitState = CircuitState.Closed;
    private int _consecutiveFailures;
    private DateTimeOffset _circuitOpenedAt;

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNameCaseInsensitive = true,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase
    };

    public GapGptClient(
        IHttpClientFactory httpClientFactory,
        IOptions<GapGptOptions> options,
        ILogger<GapGptClient> logger)
    {
        _httpClient = httpClientFactory.CreateClient("GapGptClient");
        _options = options.Value;
        _logger = logger;

        if (_options.Enabled)
        {
            var hasApiKey = !string.IsNullOrEmpty(_options.GetEffectiveApiKey());
            _logger.LogInformation(
                "GapGPT client initialized model={Model} hasApiKey={HasApiKey} primaryUrl={PrimaryUrl}",
                _options.Model, hasApiKey, _options.PrimaryBaseUrl);

            if (!hasApiKey)
            {
                _logger.LogWarning("GapGPT API key not configured. Set GAPGPT_API_KEY environment variable or ApiKey in config.");
            }
        }
        else
        {
            _logger.LogDebug("GapGPT client is disabled");
        }
    }

    public bool IsConfigured =>
        _options.Enabled && !string.IsNullOrEmpty(_options.GetEffectiveApiKey());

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
                if (_circuitState == CircuitState.Open && ShouldAttemptReset())
                {
                    _circuitState = CircuitState.HalfOpen;
                    _logger.LogInformation("GapGPT circuit breaker transitioning to HalfOpen");
                }
                return _circuitState;
            }
        }
    }

    public Task<string> SendChatAsync(string prompt, CancellationToken cancellationToken = default)
    {
        return SendChatAsync(prompt, null, null, null, false, cancellationToken);
    }

    public async Task<string> SendChatAsync(
        string prompt,
        string? model = null,
        double? temperature = null,
        int? maxTokens = null,
        bool jsonMode = false,
        CancellationToken cancellationToken = default)
    {
        var result = await SendChatWithMetadataAsync(prompt, model, temperature, maxTokens, jsonMode, cancellationToken);

        if (!result.Success || string.IsNullOrEmpty(result.Content))
        {
            throw new GapGptUnavailableException(
                result.Error ?? "Empty response from GapGPT",
                _circuitState,
                result.UsedFallback);
        }

        return result.Content;
    }

    public async Task<string> SendChatWithSystemAsync(
        string systemPrompt,
        string userPrompt,
        string? model = null,
        double? temperature = null,
        int? maxTokens = null,
        bool jsonMode = false,
        CancellationToken cancellationToken = default)
    {
        var request = GapGptChatRequest.CreateWithSystem(
            model ?? _options.Model,
            systemPrompt,
            userPrompt,
            temperature ?? _options.Temperature,
            maxTokens ?? _options.MaxTokens,
            jsonMode);

        var result = await ExecuteWithFallbackAsync(request, cancellationToken);

        if (!result.Success || string.IsNullOrEmpty(result.Content))
        {
            throw new GapGptUnavailableException(
                result.Error ?? "Empty response from GapGPT",
                _circuitState,
                result.UsedFallback);
        }

        return result.Content;
    }

    public async Task<GapGptResult> SendChatWithMetadataAsync(
        string prompt,
        string? model = null,
        double? temperature = null,
        int? maxTokens = null,
        bool jsonMode = false,
        CancellationToken cancellationToken = default)
    {
        var request = GapGptChatRequest.Create(
            model ?? _options.Model,
            prompt,
            temperature ?? _options.Temperature,
            maxTokens ?? _options.MaxTokens,
            jsonMode);

        return await ExecuteWithFallbackAsync(request, cancellationToken);
    }

    public async Task<bool> HealthCheckAsync(CancellationToken cancellationToken = default)
    {
        // Simple health check: try to list models endpoint
        var urls = new[] { _options.PrimaryBaseUrl, _options.FallbackBaseUrl };

        foreach (var baseUrl in urls)
        {
            try
            {
                using var cts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
                cts.CancelAfter(TimeSpan.FromSeconds(10));

                var request = new HttpRequestMessage(HttpMethod.Get, $"{baseUrl}/models");
                request.Headers.Add("Authorization", $"Bearer {_options.GetEffectiveApiKey()}");

                var response = await _httpClient.SendAsync(request, cts.Token);

                if (response.IsSuccessStatusCode)
                {
                    _logger.LogDebug("GapGPT health check passed url={Url}", baseUrl);
                    return true;
                }
            }
            catch (Exception ex)
            {
                _logger.LogDebug(ex, "GapGPT health check failed url={Url}", baseUrl);
            }
        }

        _logger.LogWarning("GapGPT health check failed for all URLs");
        return false;
    }

    public void ResetCircuitBreaker()
    {
        lock (_circuitLock)
        {
            _circuitState = CircuitState.Closed;
            _consecutiveFailures = 0;
            _logger.LogInformation("GapGPT circuit breaker manually reset");
        }
    }

    private async Task<GapGptResult> ExecuteWithFallbackAsync(
        GapGptChatRequest request,
        CancellationToken cancellationToken)
    {
        EnsureAvailable();

        var sw = Stopwatch.StartNew();
        var correlationId = Activity.Current?.Id ?? Guid.NewGuid().ToString("N")[..8];

        if (_options.DebugPrompts)
        {
            var promptPreview = request.Messages.LastOrDefault()?.Content ?? "";
            _logger.LogDebug(
                "GapGptSend correlationId={CorrelationId} model={Model} prompt={Prompt}",
                correlationId, request.Model, TruncateForLog(promptPreview, 500));
        }

        // Try primary URL first
        var primaryResult = await TryUrlWithRetriesAsync(
            _options.PrimaryBaseUrl,
            request,
            correlationId,
            cancellationToken);

        if (primaryResult.Success)
        {
            sw.Stop();
            RecordSuccess();
            LogSuccess(correlationId, primaryResult, sw.ElapsedMilliseconds, false);
            return primaryResult with { LatencyMs = sw.ElapsedMilliseconds };
        }

        _logger.LogWarning(
            "GapGptPrimaryFailed correlationId={CorrelationId} error={Error} tryingFallback=true",
            correlationId, primaryResult.Error);

        // Try fallback URL
        var fallbackResult = await TryUrlWithRetriesAsync(
            _options.FallbackBaseUrl,
            request,
            correlationId,
            cancellationToken);

        sw.Stop();

        if (fallbackResult.Success)
        {
            RecordSuccess();
            LogSuccess(correlationId, fallbackResult, sw.ElapsedMilliseconds, true);
            return fallbackResult with { LatencyMs = sw.ElapsedMilliseconds, UsedFallback = true };
        }

        // Both failed
        RecordFailure();
        _logger.LogError(
            "GapGptAllFailed correlationId={CorrelationId} primaryError={PrimaryError} fallbackError={FallbackError} latencyMs={LatencyMs}",
            correlationId, primaryResult.Error, fallbackResult.Error, sw.ElapsedMilliseconds);

        return GapGptResult.Failed(
            $"Both URLs failed. Primary: {primaryResult.Error}, Fallback: {fallbackResult.Error}",
            sw.ElapsedMilliseconds,
            usedFallback: true);
    }

    private async Task<GapGptResult> TryUrlWithRetriesAsync(
        string baseUrl,
        GapGptChatRequest request,
        string correlationId,
        CancellationToken cancellationToken)
    {
        Exception? lastException = null;
        string? lastError = null;

        for (var attempt = 1; attempt <= _options.MaxRetriesPerUrl; attempt++)
        {
            try
            {
                using var cts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
                cts.CancelAfter(TimeSpan.FromSeconds(_options.TimeoutSeconds));

                var httpRequest = new HttpRequestMessage(HttpMethod.Post, $"{baseUrl}/chat/completions")
                {
                    Content = JsonContent.Create(request, options: JsonOptions)
                };
                httpRequest.Headers.Add("Authorization", $"Bearer {_options.GetEffectiveApiKey()}");

                var response = await _httpClient.SendAsync(httpRequest, cts.Token);

                if (response.IsSuccessStatusCode)
                {
                    var chatResponse = await response.Content.ReadFromJsonAsync<GapGptChatResponse>(
                        JsonOptions,
                        cts.Token);

                    if (chatResponse is null)
                    {
                        lastError = "Failed to deserialize response";
                        continue;
                    }

                    var content = chatResponse.GetContent();
                    if (string.IsNullOrEmpty(content))
                    {
                        lastError = "Empty content in response";
                        continue;
                    }

                    return GapGptResult.Succeeded(
                        content,
                        baseUrl,
                        usedFallback: false,
                        latencyMs: 0,
                        chatResponse.Usage,
                        chatResponse.Model);
                }

                // Handle error response
                var errorBody = await response.Content.ReadAsStringAsync(cts.Token);
                lastError = $"HTTP {(int)response.StatusCode}: {TruncateForLog(errorBody, 200)}";

                // Check if retryable
                if (!IsRetryableStatusCode(response.StatusCode))
                {
                    _logger.LogWarning(
                        "GapGptNonRetryableError correlationId={CorrelationId} url={Url} status={Status}",
                        correlationId, baseUrl, response.StatusCode);
                    break;
                }

                if (attempt < _options.MaxRetriesPerUrl)
                {
                    var delay = CalculateBackoffDelay(attempt);
                    _logger.LogDebug(
                        "GapGptRetry correlationId={CorrelationId} url={Url} attempt={Attempt} delayMs={DelayMs}",
                        correlationId, baseUrl, attempt, delay);
                    await Task.Delay(delay, cancellationToken);
                }
            }
            catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
            {
                lastError = $"Timeout after {_options.TimeoutSeconds}s";
                lastException = null;

                if (attempt < _options.MaxRetriesPerUrl)
                {
                    var delay = CalculateBackoffDelay(attempt);
                    await Task.Delay(delay, cancellationToken);
                }
            }
            catch (HttpRequestException ex)
            {
                lastError = ex.Message;
                lastException = ex;

                if (attempt < _options.MaxRetriesPerUrl)
                {
                    var delay = CalculateBackoffDelay(attempt);
                    await Task.Delay(delay, cancellationToken);
                }
            }
            catch (JsonException ex)
            {
                lastError = $"JSON parse error: {ex.Message}";
                lastException = ex;
                break; // Don't retry JSON errors
            }
        }

        return GapGptResult.Failed(lastError ?? "Unknown error", 0);
    }

    private void EnsureAvailable()
    {
        if (!IsConfigured)
        {
            throw new GapGptUnavailableException(
                "GapGPT is not configured. Check Enabled flag and API key.",
                CircuitState.Closed);
        }

        lock (_circuitLock)
        {
            if (_circuitState == CircuitState.Open)
            {
                if (ShouldAttemptReset())
                {
                    _circuitState = CircuitState.HalfOpen;
                    _logger.LogInformation("GapGPT circuit breaker entering HalfOpen state");
                }
                else
                {
                    var remainingMs = (_circuitOpenedAt
                        .AddSeconds(_options.CircuitBreakerDurationSeconds) - DateTimeOffset.UtcNow)
                        .TotalMilliseconds;

                    throw new GapGptUnavailableException(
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
                _logger.LogInformation("GapGPT circuit breaker closed after successful request");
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
                _circuitState = CircuitState.Open;
                _circuitOpenedAt = DateTimeOffset.UtcNow;
                _logger.LogWarning("GapGPT circuit breaker reopened after HalfOpen failure");
            }
            else if (_consecutiveFailures >= _options.CircuitBreakerThreshold)
            {
                _circuitState = CircuitState.Open;
                _circuitOpenedAt = DateTimeOffset.UtcNow;
                _logger.LogWarning(
                    "GapGPT circuit breaker opened after {Failures} consecutive failures",
                    _consecutiveFailures);
            }
        }
    }

    private bool ShouldAttemptReset()
    {
        var elapsed = DateTimeOffset.UtcNow - _circuitOpenedAt;
        return elapsed.TotalSeconds >= _options.CircuitBreakerDurationSeconds;
    }

    private int CalculateBackoffDelay(int attempt)
    {
        var exponentialDelay = _options.RetryBaseDelayMs * (1 << (attempt - 1));
        var cappedDelay = Math.Min(exponentialDelay, _options.RetryMaxDelayMs);
        var jitter = _jitterRandom.Next(0, cappedDelay / 4);
        return cappedDelay + jitter;
    }

    private static bool IsRetryableStatusCode(HttpStatusCode statusCode)
    {
        return statusCode switch
        {
            HttpStatusCode.TooManyRequests => true,
            HttpStatusCode.InternalServerError => true,
            HttpStatusCode.BadGateway => true,
            HttpStatusCode.ServiceUnavailable => true,
            HttpStatusCode.GatewayTimeout => true,
            _ => false
        };
    }

    private void LogSuccess(string correlationId, GapGptResult result, long totalLatencyMs, bool usedFallback)
    {
        _logger.LogInformation(
            "GapGptComplete correlationId={CorrelationId} model={Model} usedFallback={UsedFallback} latencyMs={LatencyMs} promptTokens={PromptTokens} completionTokens={CompletionTokens}",
            correlationId,
            result.Model,
            usedFallback,
            totalLatencyMs,
            result.PromptTokens,
            result.CompletionTokens);

        if (_options.DebugPrompts && result.Content is not null)
        {
            _logger.LogDebug(
                "GapGptResponse correlationId={CorrelationId} content={Content}",
                correlationId, TruncateForLog(result.Content, 500));
        }
    }

    private static string TruncateForLog(string text, int maxLength)
    {
        if (string.IsNullOrEmpty(text)) return text;
        return text.Length <= maxLength
            ? text
            : text[..maxLength] + "...";
    }
}
