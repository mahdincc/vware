# Phase 5: Enrichment Queue Health Metrics

## Why This Matters
The `LlmEnrichmentQueue` silently drops requests when full and silently degrades when handlers are stuck. You have no visibility into whether the enrichment pipeline is healthy unless you check Serilog logs manually. This phase adds structured health metrics and alerts.

## Current State

### LlmEnrichmentQueue (from `Core/Enrichment/LlmEnrichmentQueue.cs`)
```csharp
public sealed class LlmEnrichmentQueue : ILlmEnrichmentQueue
{
    private readonly ConcurrentQueue<EnrichmentRequest> _queue;
    private readonly LlmEnrichmentOptions _options;

    // Already tracks:
    public int Count { get; }
    public bool IsAccepting { get; }
    public bool TryEnqueue(EnrichmentRequest request);
    public IReadOnlyList<EnrichmentRequest> TryDequeueBatch(int maxCount);
    public QueueStats GetStats();
}

public record QueueStats
{
    public int PendingCount { get; init; }
    public int Capacity { get; init; }
    public long TotalEnqueued { get; init; }
    public long TotalProcessed { get; init; }
    public long TotalDropped { get; init; }
    public DateTimeOffset? LastEnqueuedAt { get; init; }
    public DateTimeOffset? LastProcessedAt { get; init; }
}
```

### LlmEnrichmentBackgroundService (from `Infrastructure/LlmEnrichmentBackgroundService.cs`)
- Polls queue at `ProcessingIntervalMs` (100ms)
- Dequeues batches of `BatchSize` (10)
- Limits concurrency with `MaxConcurrentRequests` (3)
- Routes to `IEnrichmentHandler` by `EnrichmentType`

### What's Missing
1. **No health check** — ASP.NET health checks don't monitor the enrichment queue
2. **No alerting** when drop rate exceeds threshold
3. **No metric** for "handler processing time" (slow handlers silently degrade throughput)
4. **No detection** for "queue growing but not draining" (stuck consumer)

---

## Step 1: Create Enrichment Health Check

```
File: Client/VWare.Crawler.Service/Infrastructure/EnrichmentQueueHealthCheck.cs
Namespace: VWare.Crawler.Service.Infrastructure
```

```csharp
public sealed class EnrichmentQueueHealthCheck : IHealthCheck
{
    private readonly ILlmEnrichmentQueue _queue;
    private readonly LlmEnrichmentOptions _options;
    private readonly ILogger<EnrichmentQueueHealthCheck> _logger;

    // Thresholds
    private const double MaxDropRatePercent = 10.0;
    private const int StaleMinutes = 5;
    private const double HighPressurePercent = 80.0;

    public EnrichmentQueueHealthCheck(
        ILlmEnrichmentQueue queue,
        IOptions<LlmEnrichmentOptions> options,
        ILogger<EnrichmentQueueHealthCheck> logger)
    {
        _queue = queue;
        _options = options.Value;
        _logger = logger;
    }

    public Task<HealthCheckResult> CheckHealthAsync(
        HealthCheckContext context,
        CancellationToken cancellationToken = default)
    {
        if (!_options.Enabled)
            return Task.FromResult(HealthCheckResult.Healthy("Enrichment disabled"));

        var stats = _queue.GetStats();
        var data = new Dictionary<string, object>
        {
            ["pending"] = stats.PendingCount,
            ["capacity"] = stats.Capacity,
            ["totalEnqueued"] = stats.TotalEnqueued,
            ["totalProcessed"] = stats.TotalProcessed,
            ["totalDropped"] = stats.TotalDropped,
            ["lastEnqueuedAt"] = stats.LastEnqueuedAt?.ToString("O") ?? "never",
            ["lastProcessedAt"] = stats.LastProcessedAt?.ToString("O") ?? "never"
        };

        // Check 1: Drop rate
        if (stats.TotalEnqueued > 0)
        {
            var dropRate = (double)stats.TotalDropped / stats.TotalEnqueued * 100;
            data["dropRatePercent"] = dropRate;

            if (dropRate > MaxDropRatePercent)
            {
                return Task.FromResult(HealthCheckResult.Degraded(
                    $"Drop rate {dropRate:F1}% exceeds {MaxDropRatePercent}% threshold",
                    data: data));
            }
        }

        // Check 2: Stale consumer (items enqueued but not processed recently)
        if (stats.PendingCount > 0 && stats.LastProcessedAt.HasValue)
        {
            var staleDuration = DateTimeOffset.UtcNow - stats.LastProcessedAt.Value;
            data["staleDurationMinutes"] = staleDuration.TotalMinutes;

            if (staleDuration.TotalMinutes > StaleMinutes)
            {
                return Task.FromResult(HealthCheckResult.Degraded(
                    $"Queue has {stats.PendingCount} pending items but consumer hasn't processed in {staleDuration.TotalMinutes:F1} min",
                    data: data));
            }
        }

        // Check 3: High pressure (queue near capacity)
        var pressurePercent = stats.Capacity > 0
            ? (double)stats.PendingCount / stats.Capacity * 100
            : 0;
        data["pressurePercent"] = pressurePercent;

        if (pressurePercent > HighPressurePercent)
        {
            return Task.FromResult(HealthCheckResult.Degraded(
                $"Queue at {pressurePercent:F0}% capacity ({stats.PendingCount}/{stats.Capacity})",
                data: data));
        }

        return Task.FromResult(HealthCheckResult.Healthy(
            $"Queue healthy: {stats.PendingCount} pending, {stats.TotalProcessed} processed, {stats.TotalDropped} dropped",
            data: data));
    }
}
```

---

## Step 2: Add Handler-Level Metrics

Extend the enrichment handlers to track processing time. Add an `EnrichmentMetrics` class.

```
File: Client/VWare.Crawler.Service/Core/Enrichment/EnrichmentMetrics.cs
Namespace: VWare.Crawler.Service.Core.Enrichment
```

```csharp
public sealed class EnrichmentMetrics
{
    private long _totalProcessed;
    private long _totalFailed;
    private long _totalLatencyMs;
    private long _totalFallbacks;
    private readonly ConcurrentDictionary<EnrichmentType, HandlerMetrics> _perHandler = new();

    public void RecordSuccess(EnrichmentType type, long latencyMs)
    {
        Interlocked.Increment(ref _totalProcessed);
        Interlocked.Add(ref _totalLatencyMs, latencyMs);
        GetOrAdd(type).RecordSuccess(latencyMs);
    }

    public void RecordFailure(EnrichmentType type, long latencyMs)
    {
        Interlocked.Increment(ref _totalFailed);
        Interlocked.Add(ref _totalLatencyMs, latencyMs);
        GetOrAdd(type).RecordFailure(latencyMs);
    }

    public void RecordFallback(EnrichmentType type)
    {
        Interlocked.Increment(ref _totalFallbacks);
        GetOrAdd(type).RecordFallback();
    }

    public EnrichmentMetricsSnapshot GetSnapshot() => new()
    {
        TotalProcessed = Interlocked.Read(ref _totalProcessed),
        TotalFailed = Interlocked.Read(ref _totalFailed),
        TotalFallbacks = Interlocked.Read(ref _totalFallbacks),
        AverageLatencyMs = _totalProcessed > 0
            ? Interlocked.Read(ref _totalLatencyMs) / (double)_totalProcessed
            : 0,
        PerHandler = _perHandler.ToDictionary(
            kvp => kvp.Key,
            kvp => kvp.Value.GetSnapshot())
    };

    private HandlerMetrics GetOrAdd(EnrichmentType type) =>
        _perHandler.GetOrAdd(type, _ => new HandlerMetrics());
}

public sealed class HandlerMetrics
{
    private long _processed;
    private long _failed;
    private long _fallbacks;
    private long _totalLatencyMs;

    public void RecordSuccess(long latencyMs)
    {
        Interlocked.Increment(ref _processed);
        Interlocked.Add(ref _totalLatencyMs, latencyMs);
    }

    public void RecordFailure(long latencyMs)
    {
        Interlocked.Increment(ref _failed);
        Interlocked.Add(ref _totalLatencyMs, latencyMs);
    }

    public void RecordFallback() => Interlocked.Increment(ref _fallbacks);

    public HandlerMetricsSnapshot GetSnapshot() => new()
    {
        Processed = Interlocked.Read(ref _processed),
        Failed = Interlocked.Read(ref _failed),
        Fallbacks = Interlocked.Read(ref _fallbacks),
        AverageLatencyMs = _processed > 0
            ? Interlocked.Read(ref _totalLatencyMs) / (double)_processed
            : 0
    };
}

public sealed class EnrichmentMetricsSnapshot
{
    public long TotalProcessed { get; init; }
    public long TotalFailed { get; init; }
    public long TotalFallbacks { get; init; }
    public double AverageLatencyMs { get; init; }
    public IReadOnlyDictionary<EnrichmentType, HandlerMetricsSnapshot> PerHandler { get; init; }
        = new Dictionary<EnrichmentType, HandlerMetricsSnapshot>();
}

public sealed class HandlerMetricsSnapshot
{
    public long Processed { get; init; }
    public long Failed { get; init; }
    public long Fallbacks { get; init; }
    public double AverageLatencyMs { get; init; }
}
```

---

## Step 3: Wire Metrics into LlmEnrichmentBackgroundService

### Modification Target
`Client/VWare.Crawler.Service/Infrastructure/LlmEnrichmentBackgroundService.cs`

### Change
Inject `EnrichmentMetrics` and record outcomes after each handler invocation:

```csharp
// After handler processes a request:
var sw = Stopwatch.StartNew();
var result = await handler.HandleAsync(request, cancellationToken);
sw.Stop();

if (result.Success)
    _metrics.RecordSuccess(request.Type, sw.ElapsedMilliseconds);
else if (result.IsFallback)
    _metrics.RecordFallback(request.Type);
else
    _metrics.RecordFailure(request.Type, sw.ElapsedMilliseconds);
```

---

## Step 4: Unit Tests for Queue Health

```
File: Client/VWare.Crawler.Service.Tests/Enrichment/LlmEnrichmentQueueTests.cs
Namespace: VWare.Crawler.Service.Tests.Enrichment
```

```csharp
public sealed class LlmEnrichmentQueueTests
{
    [Fact]
    public void Enqueue_WhenEnabled_Succeeds()
    {
        var queue = CreateQueue(enabled: true, capacity: 10);
        var request = CreateRequest("test-1");

        queue.TryEnqueue(request).Should().BeTrue();
        queue.Count.Should().Be(1);
    }

    [Fact]
    public void Enqueue_WhenDisabled_ReturnsFalse()
    {
        var queue = CreateQueue(enabled: false, capacity: 10);
        var request = CreateRequest("test-1");

        queue.TryEnqueue(request).Should().BeFalse();
    }

    [Fact]
    public void Enqueue_WhenFull_DropsAndIncrementsCounter()
    {
        var queue = CreateQueue(enabled: true, capacity: 2);
        queue.TryEnqueue(CreateRequest("1")).Should().BeTrue();
        queue.TryEnqueue(CreateRequest("2")).Should().BeTrue();
        queue.TryEnqueue(CreateRequest("3")).Should().BeFalse();

        var stats = queue.GetStats();
        stats.TotalDropped.Should().Be(1);
        stats.TotalEnqueued.Should().Be(2);
    }

    [Fact]
    public void DequeueBatch_ReturnsUpToMaxCount()
    {
        var queue = CreateQueue(enabled: true, capacity: 100);
        for (int i = 0; i < 20; i++)
            queue.TryEnqueue(CreateRequest($"item-{i}"));

        var batch = queue.TryDequeueBatch(10);
        batch.Count.Should().Be(10);
        queue.Count.Should().Be(10);
    }

    [Fact]
    public void Stats_TracksEnqueuedAndProcessed()
    {
        var queue = CreateQueue(enabled: true, capacity: 100);
        queue.TryEnqueue(CreateRequest("1"));
        queue.TryEnqueue(CreateRequest("2"));
        queue.TryDequeueBatch(1);

        var stats = queue.GetStats();
        stats.TotalEnqueued.Should().Be(2);
        stats.PendingCount.Should().Be(1);
    }

    [Fact]
    public void IsAccepting_FalseWhenAtCapacity()
    {
        var queue = CreateQueue(enabled: true, capacity: 1);
        queue.TryEnqueue(CreateRequest("1"));
        queue.IsAccepting.Should().BeFalse();
    }

    // Helpers...
    private static LlmEnrichmentQueue CreateQueue(bool enabled, int capacity)
    {
        var options = Options.Create(new LlmEnrichmentOptions
        {
            Enabled = enabled,
            QueueCapacity = capacity
        });
        return new LlmEnrichmentQueue(options);
    }

    private static ErrorTriageRequest CreateRequest(string id) => new()
    {
        CorrelationId = id,
        ErrorType = "Test",
        ErrorMessage = "test",
        Shop = "Test",
        Url = "https://test",
        AttemptNo = 1,
        MaxAttempts = 3
    };
}
```

---

## Step 5: Register Health Check

In `Program.cs`, where health checks are configured:

```csharp
services.AddHealthChecks()
    .AddCheck<OllamaHealthCheck>("ollama")
    .AddCheck<GapGptHealthCheck>("gapgpt")
    .AddCheck<EnrichmentQueueHealthCheck>("enrichment-queue"); // NEW
```

---

## Step 6: Periodic Metrics Logging

Add a periodic log entry in `LlmEnrichmentBackgroundService` that dumps metrics every N minutes:

```csharp
// In ExecuteAsync loop, every 5 minutes:
if (_metricsLogStopwatch.Elapsed.TotalMinutes >= 5)
{
    var snapshot = _metrics.GetSnapshot();
    _logger.LogInformation(
        "EnrichmentMetrics: processed={Processed} failed={Failed} fallbacks={Fallbacks} avgLatency={AvgMs:F0}ms",
        snapshot.TotalProcessed, snapshot.TotalFailed, snapshot.TotalFallbacks, snapshot.AverageLatencyMs);

    foreach (var (type, handler) in snapshot.PerHandler)
    {
        _logger.LogInformation(
            "EnrichmentHandler[{Type}]: processed={Processed} failed={Failed} avgLatency={AvgMs:F0}ms",
            type, handler.Processed, handler.Failed, handler.AverageLatencyMs);
    }

    _metricsLogStopwatch.Restart();
}
```

---

## Verification Checklist

- [ ] `EnrichmentQueueHealthCheck` created with 3 checks (drop rate, stale consumer, pressure)
- [ ] `EnrichmentMetrics` tracks per-handler success/failure/fallback/latency
- [ ] `LlmEnrichmentBackgroundService` records metrics after each handler call
- [ ] Periodic metrics logging every 5 minutes
- [ ] Health check registered in DI
- [ ] `LlmEnrichmentQueueTests` covers enqueue, dequeue, capacity, stats
- [ ] Health endpoint shows enrichment queue status

## Files to Create
| File | Type |
|------|------|
| `Infrastructure/EnrichmentQueueHealthCheck.cs` | New |
| `Core/Enrichment/EnrichmentMetrics.cs` | New |
| `Tests/Enrichment/LlmEnrichmentQueueTests.cs` | New |

## Files to Modify
| File | Change |
|------|--------|
| `Infrastructure/LlmEnrichmentBackgroundService.cs` | Inject metrics, record outcomes, periodic logging |
| `Program.cs` | Register health check and metrics singleton |
