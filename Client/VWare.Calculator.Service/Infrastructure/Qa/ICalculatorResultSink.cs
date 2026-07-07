namespace VWare.Calculator.Service.Infrastructure.Qa;

/// <summary>
/// Abstraction for Calculator result output.
/// Enables pluggable sinks without touching pricing logic.
/// </summary>
public interface ICalculatorResultSink
{
    /// <summary>
    /// Gets the name of this sink for logging purposes.
    /// </summary>
    string Name { get; }

    /// <summary>
    /// Gets the run mode this sink is designed for.
    /// </summary>
    RunMode Mode { get; }

    /// <summary>
    /// Saves the calculator results to the sink's target.
    /// </summary>
    /// <param name="rows">The rows to save.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>Result containing success status and statistics.</returns>
    Task<SinkResult> SaveAsync(IReadOnlyList<CalculatorQaRow> rows, CancellationToken ct = default);
}

/// <summary>
/// Result of a sink save operation.
/// </summary>
public record SinkResult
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
    /// Number of rows that matched in target (for QA sheet).
    /// </summary>
    public int RowsMatched { get; init; }

    /// <summary>
    /// Number of rows not found in target (for QA sheet).
    /// </summary>
    public int RowsMissing { get; init; }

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
    public static SinkResult Ok(int written, int matched = 0, int missing = 0, TimeSpan? duration = null)
    {
        return new SinkResult
        {
            Success = true,
            RowsWritten = written,
            RowsMatched = matched,
            RowsMissing = missing,
            Duration = duration ?? TimeSpan.Zero
        };
    }

    /// <summary>
    /// Creates a failure result.
    /// </summary>
    public static SinkResult Fail(string error, int failed = 0, TimeSpan? duration = null)
    {
        return new SinkResult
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
public class QaRunCounters
{
    // Row preparation
    public int QaRowsPrepared { get; set; }
    public int QaRowsWithSupplier { get; set; }
    public int QaRowsNoSupplier { get; set; }

    // Sheet matching
    public int QaRowsMatchedInSheet { get; set; }
    public int QaRowsMissingInSheet { get; set; }

    // Write results
    public int QaRowsWritten { get; set; }
    public int QaRowsFailedWrite { get; set; }

    // Match strategy breakdown
    public int MatchedByUniqId { get; set; }
    public int MatchedByLinkColor { get; set; }
    public int MatchedByLinkOnly { get; set; }
    public int MatchedByProductNumberColor { get; set; }
    public int MatchedByParentProductId { get; set; }
    public int MatchedByProductNumberOnly { get; set; }
    public int MatchedByFloorPriceOnly { get; set; }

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

    /// <summary>
    /// Increments the match strategy counter based on the strategy name.
    /// </summary>
    public void IncrementMatchStrategy(string? strategy)
    {
        switch (strategy?.ToUpperInvariant())
        {
            case "UNIQID":
                MatchedByUniqId++;
                break;
            case "LINK+COLOR":
            case "LINKCOLOR":
                MatchedByLinkColor++;
                break;
            case "LINK":
            case "LINKONLY":
                MatchedByLinkOnly++;
                break;
            case "PRODUCTNUMBER+COLOR":
            case "PRODUCTNUMBERCOLOR":
                MatchedByProductNumberColor++;
                break;
            case "PARENTPRODUCTID":
            case "PARENTPRODUCTID+COLOR":
                MatchedByParentProductId++;
                break;
            case "PRODUCTNUMBER":
            case "PRODUCTNUMBERONLY":
                MatchedByProductNumberOnly++;
                break;
            case "FLOORPRICEONLY":
            case "FLOOR":
                MatchedByFloorPriceOnly++;
                break;
        }
    }
}
