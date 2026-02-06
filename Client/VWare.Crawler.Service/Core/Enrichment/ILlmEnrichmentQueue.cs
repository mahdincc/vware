namespace VWare.Crawler.Service.Core.Enrichment;

/// <summary>
/// Queue for non-blocking LLM enrichment requests.
/// Requests are processed asynchronously by background service.
/// </summary>
public interface ILlmEnrichmentQueue
{
    /// <summary>
    /// Current number of pending requests in the queue.
    /// </summary>
    int Count { get; }

    /// <summary>
    /// Whether the queue is accepting new requests.
    /// Returns false if queue is full or disabled.
    /// </summary>
    bool IsAccepting { get; }

    /// <summary>
    /// Enqueue a request for LLM enrichment.
    /// Fire-and-forget - returns immediately.
    /// </summary>
    /// <param name="request">The enrichment request.</param>
    /// <returns>True if enqueued successfully, false if queue is full or disabled.</returns>
    bool TryEnqueue(EnrichmentRequest request);

    /// <summary>
    /// Try to dequeue a batch of requests for processing.
    /// </summary>
    /// <param name="maxCount">Maximum number of requests to dequeue.</param>
    /// <returns>List of dequeued requests.</returns>
    IReadOnlyList<EnrichmentRequest> TryDequeueBatch(int maxCount);

    /// <summary>
    /// Get queue statistics for monitoring.
    /// </summary>
    QueueStats GetStats();
}

/// <summary>
/// Queue statistics for observability.
/// </summary>
public sealed record QueueStats
{
    public int PendingCount { get; init; }
    public int Capacity { get; init; }
    public long TotalEnqueued { get; init; }
    public long TotalProcessed { get; init; }
    public long TotalDropped { get; init; }
    public DateTimeOffset? LastEnqueuedAt { get; init; }
    public DateTimeOffset? LastProcessedAt { get; init; }
}
