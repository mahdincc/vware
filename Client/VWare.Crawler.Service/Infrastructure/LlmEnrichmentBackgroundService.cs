using System.Diagnostics;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using VWare.Crawler.Service.Configuration;
using VWare.Crawler.Service.Core.AI;
using VWare.Crawler.Service.Core.Enrichment;

namespace VWare.Crawler.Service.Infrastructure;

/// <summary>
/// Background service that processes LLM enrichment requests from the queue.
/// Runs asynchronously without blocking the main crawl pipeline.
/// </summary>
public sealed class LlmEnrichmentBackgroundService : BackgroundService
{
    private readonly ILlmEnrichmentQueue _queue;
    private readonly IOllamaClient _ollamaClient;
    private readonly IEnumerable<IEnrichmentHandler> _handlers;
    private readonly LlmEnrichmentOptions _options;
    private readonly ILogger<LlmEnrichmentBackgroundService> _logger;

    private readonly Dictionary<EnrichmentType, IEnrichmentHandler> _handlerMap;
    private readonly SemaphoreSlim _concurrencyLimiter;

    public LlmEnrichmentBackgroundService(
        ILlmEnrichmentQueue queue,
        IOllamaClient ollamaClient,
        IEnumerable<IEnrichmentHandler> handlers,
        IOptions<LlmEnrichmentOptions> options,
        ILogger<LlmEnrichmentBackgroundService> logger)
    {
        _queue = queue;
        _ollamaClient = ollamaClient;
        _handlers = handlers;
        _options = options.Value;
        _logger = logger;

        _handlerMap = handlers.ToDictionary(h => h.HandlerType);
        _concurrencyLimiter = new SemaphoreSlim(_options.MaxConcurrentRequests);

        _logger.LogInformation(
            "LlmEnrichmentService initialized handlers={Handlers} maxConcurrent={MaxConcurrent}",
            string.Join(", ", _handlerMap.Keys), _options.MaxConcurrentRequests);
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        if (!_options.Enabled)
        {
            _logger.LogWarning("LlmEnrichmentService is disabled, exiting");
            return;
        }

        _logger.LogInformation("LlmEnrichmentService starting");

        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                await ProcessBatchAsync(stoppingToken);
                await Task.Delay(_options.ProcessingIntervalMs, stoppingToken);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                _logger.LogInformation("LlmEnrichmentService stopping gracefully");
                break;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "LlmEnrichmentService unexpected error, continuing");
                await Task.Delay(1000, stoppingToken); // Brief pause on error
            }
        }

        _logger.LogInformation("LlmEnrichmentService stopped");
    }

    private async Task ProcessBatchAsync(CancellationToken cancellationToken)
    {
        var batch = _queue.TryDequeueBatch(_options.BatchSize);

        if (batch.Count == 0)
            return;

        _logger.LogDebug(
            "LlmEnrichmentBatch processing batchSize={BatchSize} queueRemaining={QueueRemaining}",
            batch.Count, _queue.Count);

        // Process requests with concurrency limiting
        var tasks = batch.Select(request => ProcessWithLimitAsync(request, cancellationToken));
        await Task.WhenAll(tasks);
    }

    private async Task ProcessWithLimitAsync(EnrichmentRequest request, CancellationToken cancellationToken)
    {
        await _concurrencyLimiter.WaitAsync(cancellationToken);
        try
        {
            await ProcessRequestAsync(request, cancellationToken);
        }
        finally
        {
            _concurrencyLimiter.Release();
        }
    }

    private async Task ProcessRequestAsync(EnrichmentRequest request, CancellationToken cancellationToken)
    {
        var sw = Stopwatch.StartNew();

        if (!_handlerMap.TryGetValue(request.Type, out var handler))
        {
            _logger.LogWarning(
                "LlmEnrichment no handler for type={Type} correlationId={CorrelationId}",
                request.Type, request.CorrelationId);
            return;
        }

        EnrichmentResult result;

        try
        {
            // Check if Ollama is available
            if (!_ollamaClient.IsAvailable)
            {
                result = handler.CreateFallback(request);
                _logger.LogDebug(
                    "LlmEnrichment fallback reason=ollama_unavailable type={Type} correlationId={CorrelationId} circuit={CircuitState}",
                    request.Type, request.CorrelationId, _ollamaClient.CircuitState);
            }
            else
            {
                result = await handler.HandleAsync(request, cancellationToken);
            }

            sw.Stop();

            _logger.LogInformation(
                "LlmEnrichment complete type={Type} correlationId={CorrelationId} success={Success} fallback={IsFallback} latencyMs={LatencyMs}",
                request.Type, request.CorrelationId, result.Success, result.IsFallback, sw.ElapsedMilliseconds);

            // Invoke callback if provided
            InvokeCallback(request, result);
        }
        catch (OllamaUnavailableException ex)
        {
            sw.Stop();
            result = handler.CreateFallback(request);

            _logger.LogWarning(
                "LlmEnrichment ollama unavailable type={Type} correlationId={CorrelationId} circuit={CircuitState} error={Error}",
                request.Type, request.CorrelationId, ex.CircuitState, ex.Message);

            InvokeCallback(request, result);
        }
        catch (OllamaTimeoutException ex)
        {
            sw.Stop();
            result = handler.CreateFallback(request);

            _logger.LogWarning(
                "LlmEnrichment timeout type={Type} correlationId={CorrelationId} timeoutSec={TimeoutSeconds}",
                request.Type, request.CorrelationId, ex.TimeoutSeconds);

            InvokeCallback(request, result);
        }
        catch (Exception ex)
        {
            sw.Stop();

            _logger.LogError(ex,
                "LlmEnrichment failed type={Type} correlationId={CorrelationId} error={Error}",
                request.Type, request.CorrelationId, ex.Message);

            // Still try to invoke callback with fallback
            try
            {
                result = handler.CreateFallback(request);
                InvokeCallback(request, result);
            }
            catch
            {
                // Ignore callback errors
            }
        }
    }

    private static void InvokeCallback(EnrichmentRequest request, EnrichmentResult result)
    {
        switch (request)
        {
            case MatchExplanationRequest mer when mer.OnCompleted is not null:
                mer.OnCompleted((MatchExplanationResult)result);
                break;

            case ErrorTriageRequest etr when etr.OnCompleted is not null:
                etr.OnCompleted((ErrorTriageResult)result);
                break;

            case QaEnrichmentRequest qer when qer.OnCompleted is not null:
                qer.OnCompleted((QaEnrichmentResult)result);
                break;

            case PersianNormalizationRequest pnr when pnr.OnCompleted is not null:
                pnr.OnCompleted((PersianNormalizationResult)result);
                break;
        }
    }

    public override void Dispose()
    {
        _concurrencyLimiter.Dispose();
        base.Dispose();
    }
}
