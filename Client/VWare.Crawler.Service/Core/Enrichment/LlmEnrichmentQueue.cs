using System.Collections.Concurrent;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using VWare.Crawler.Service.Configuration;

namespace VWare.Crawler.Service.Core.Enrichment;

/// <summary>
/// Thread-safe bounded queue for LLM enrichment requests.
/// Implements graceful degradation by dropping requests when full.
/// </summary>
public sealed class LlmEnrichmentQueue : ILlmEnrichmentQueue
{
    private readonly ConcurrentQueue<EnrichmentRequest> _queue = new();
    private readonly LlmEnrichmentOptions _options;
    private readonly ILogger<LlmEnrichmentQueue> _logger;

    private long _totalEnqueued;
    private long _totalProcessed;
    private long _totalDropped;
    private DateTimeOffset? _lastEnqueuedAt;
    private DateTimeOffset? _lastProcessedAt;

    public LlmEnrichmentQueue(
        IOptions<LlmEnrichmentOptions> options,
        ILogger<LlmEnrichmentQueue> logger)
    {
        _options = options.Value;
        _logger = logger;
    }

    public int Count => _queue.Count;

    public bool IsAccepting => _options.Enabled && _queue.Count < _options.QueueCapacity;

    public bool TryEnqueue(EnrichmentRequest request)
    {
        if (!_options.Enabled)
        {
            _logger.LogDebug(
                "LlmEnqueue rejected=disabled type={Type} correlationId={CorrelationId}",
                request.Type, request.CorrelationId);
            return false;
        }

        if (_queue.Count >= _options.QueueCapacity)
        {
            Interlocked.Increment(ref _totalDropped);
            _logger.LogWarning(
                "LlmEnqueue rejected=queue_full type={Type} correlationId={CorrelationId} queueDepth={QueueDepth} capacity={Capacity}",
                request.Type, request.CorrelationId, _queue.Count, _options.QueueCapacity);
            return false;
        }

        _queue.Enqueue(request);
        Interlocked.Increment(ref _totalEnqueued);
        _lastEnqueuedAt = DateTimeOffset.UtcNow;

        _logger.LogDebug(
            "LlmEnqueue success type={Type} correlationId={CorrelationId} queueDepth={QueueDepth}",
            request.Type, request.CorrelationId, _queue.Count);

        return true;
    }

    public IReadOnlyList<EnrichmentRequest> TryDequeueBatch(int maxCount)
    {
        var batch = new List<EnrichmentRequest>(Math.Min(maxCount, _queue.Count));

        while (batch.Count < maxCount && _queue.TryDequeue(out var request))
        {
            batch.Add(request);
            Interlocked.Increment(ref _totalProcessed);
        }

        if (batch.Count > 0)
        {
            _lastProcessedAt = DateTimeOffset.UtcNow;
        }

        return batch;
    }

    public QueueStats GetStats()
    {
        return new QueueStats
        {
            PendingCount = _queue.Count,
            Capacity = _options.QueueCapacity,
            TotalEnqueued = Interlocked.Read(ref _totalEnqueued),
            TotalProcessed = Interlocked.Read(ref _totalProcessed),
            TotalDropped = Interlocked.Read(ref _totalDropped),
            LastEnqueuedAt = _lastEnqueuedAt,
            LastProcessedAt = _lastProcessedAt
        };
    }
}
