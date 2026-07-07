namespace Viravin.TapsiShop.Service.Core.Qa;

/// <summary>
/// Abstraction for TapsiShop QA result output.
/// Enables pluggable sinks without touching pricing logic.
/// Mirrors ICalculatorResultSink from VWare.Calculator.Service.
/// </summary>
public interface ITapsiQaSink
{
    /// <summary>
    /// Gets the name of this sink for logging purposes.
    /// </summary>
    string Name { get; }

    /// <summary>
    /// Gets the run mode this sink is designed for.
    /// </summary>
    TapsiRunMode Mode { get; }

    /// <summary>
    /// Saves the TapsiShop QA results to the sink's target.
    /// </summary>
    /// <param name="rows">The rows to save.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>Result containing success status and statistics.</returns>
    Task<TapsiSinkResult> SaveAsync(IReadOnlyList<TapsiQaRow> rows, CancellationToken ct = default);
}

/// <summary>
/// Result of a sink save operation.
/// </summary>
public sealed record TapsiSinkResult
{
    /// <summary>
    /// Whether the operation succeeded overall.
    /// </summary>
    public bool Success { get; init; }

    /// <summary>
    /// Error message if failed.
    /// </summary>
    public string? Error { get; init; }

    /// <summary>
    /// Number of rows successfully written.
    /// </summary>
    public int RowsWritten { get; init; }

    /// <summary>
    /// Number of rows that failed to write.
    /// </summary>
    public int RowsFailed { get; init; }

    /// <summary>
    /// Duration of the save operation.
    /// </summary>
    public TimeSpan Duration { get; init; }

    /// <summary>
    /// Creates a success result.
    /// </summary>
    public static TapsiSinkResult Ok(int written, TimeSpan? duration = null)
    {
        return new TapsiSinkResult
        {
            Success = true,
            RowsWritten = written,
            Duration = duration ?? TimeSpan.Zero
        };
    }

    /// <summary>
    /// Creates a failure result.
    /// </summary>
    public static TapsiSinkResult Fail(string error, int failed = 0, TimeSpan? duration = null)
    {
        return new TapsiSinkResult
        {
            Success = false,
            Error = error,
            RowsFailed = failed,
            Duration = duration ?? TimeSpan.Zero
        };
    }
}

/// <summary>
/// QA-specific counters for run summary.
/// </summary>
public sealed class TapsiQaRunCounters
{
    // Row preparation
    public int QaRowsPrepared { get; set; }
    public int QaRowsWithSupplier { get; set; }
    public int QaRowsNoSupplier { get; set; }

    // Guard decisions
    public int GuardAllowed { get; set; }
    public int GuardBlocked { get; set; }

    // API results
    public int ApiSuccess { get; set; }
    public int ApiFailed { get; set; }
    public int ApiSkipped { get; set; }
    public int ApiDryRun { get; set; }

    // Write results
    public int QaRowsWritten { get; set; }
    public int QaRowsFailedWrite { get; set; }

    // Error flag breakdown (top tokens)
    public Dictionary<string, int> ErrorFlagCounts { get; } = new(StringComparer.OrdinalIgnoreCase);

    /// <summary>
    /// Increments the count for a specific error flag.
    /// </summary>
    public void IncrementErrorFlag(string token)
    {
        if (string.IsNullOrWhiteSpace(token)) return;

        // Split multiple flags
        foreach (var flag in token.Split('|', StringSplitOptions.RemoveEmptyEntries))
        {
            var trimmed = flag.Trim();
            if (!string.IsNullOrEmpty(trimmed))
            {
                ErrorFlagCounts.TryGetValue(trimmed, out var count);
                ErrorFlagCounts[trimmed] = count + 1;
            }
        }
    }

    /// <summary>
    /// Gets the top N error flags by count.
    /// </summary>
    public IEnumerable<(string Flag, int Count)> GetTopErrorFlags(int n = 10)
    {
        return ErrorFlagCounts
            .OrderByDescending(kv => kv.Value)
            .Take(n)
            .Select(kv => (kv.Key, kv.Value));
    }
}
