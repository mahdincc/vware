using System.Diagnostics;
using Serilog;

namespace VWare.Calculator.Service.Infrastructure.Qa;

/// <summary>
/// Live sink that updates SnappShop panel via API.
/// This is a wrapper that integrates with the existing update logic in Core.cs.
///
/// Note: The actual SnappShop API calls are still handled by Core.cs.
/// This sink serves as a marker/abstraction for the live mode and
/// validates that we're not in QA mode when updates are attempted.
/// </summary>
public class SnappShopApiSink : ICalculatorResultSink
{
    private static readonly Serilog.ILogger _logger = Log.ForContext<SnappShopApiSink>();

    public string Name => "SnappShopApiSink";
    public RunMode Mode => RunMode.Live;

    /// <summary>
    /// Gets whether SnappShop API calls are allowed.
    /// This is used as a guard in Core.cs before making API calls.
    /// </summary>
    public bool IsApiCallAllowed { get; private set; } = true;

    /// <summary>
    /// Disables API calls. Used when switching to QA mode.
    /// </summary>
    public void DisableApiCalls()
    {
        IsApiCallAllowed = false;
        _logger.Warning("{Sink}: API calls DISABLED - QA mode active", Name);
    }

    /// <summary>
    /// Enables API calls. Used when in Live mode.
    /// </summary>
    public void EnableApiCalls()
    {
        IsApiCallAllowed = true;
        _logger.Information("{Sink}: API calls ENABLED - Live mode active", Name);
    }

    /// <summary>
    /// Validates that API calls are allowed before proceeding.
    /// Throws if in QA mode to prevent accidental updates.
    /// </summary>
    public void ValidateApiCallAllowed(string operation)
    {
        if (!IsApiCallAllowed)
        {
            var msg = $"SnappShop API call blocked: {operation}. QA mode is active - API calls are disabled.";
            _logger.Error("{Sink}: {Message}", Name, msg);
            throw new InvalidOperationException(msg);
        }
    }

    /// <summary>
    /// The actual SnappShop updates are handled by Core.cs.
    /// This method is provided for interface compliance but logs a warning
    /// if called directly, as updates should go through the existing Core.cs logic.
    /// </summary>
    public Task<SinkResult> SaveAsync(IReadOnlyList<CalculatorQaRow> rows, CancellationToken ct = default)
    {
        var sw = Stopwatch.StartNew();

        if (!IsApiCallAllowed)
        {
            return Task.FromResult(SinkResult.Fail(
                "SnappShop API calls are disabled in QA mode.",
                failed: rows.Count,
                duration: sw.Elapsed));
        }

        // In Live mode, the actual updates are handled by the existing logic in Core.cs
        // (ProductUpdateAsync calls at lines 1761 and 1861).
        // This sink is mainly used for:
        // 1. Mode validation
        // 2. Potential future refactoring to move all update logic here

        _logger.Debug("{Sink}: SaveAsync called with {Count} rows. Updates handled by Core.cs.",
            Name, rows.Count);

        sw.Stop();
        return Task.FromResult(SinkResult.Ok(rows.Count, duration: sw.Elapsed));
    }
}

/// <summary>
/// Static guard to prevent SnappShop API calls in QA mode.
/// This should be checked before any SnappShop API call.
/// </summary>
public static class SnappShopApiGuard
{
    private static RunMode _currentMode = RunMode.Live;
    private static readonly object _lock = new();

    /// <summary>
    /// Gets the current run mode.
    /// </summary>
    public static RunMode CurrentMode
    {
        get
        {
            lock (_lock) return _currentMode;
        }
    }

    /// <summary>
    /// Sets the run mode.
    /// </summary>
    public static void SetMode(RunMode mode)
    {
        lock (_lock)
        {
            _currentMode = mode;
            Log.Warning("SnappShopApiGuard: Mode set to {Mode}", mode);
        }
    }

    /// <summary>
    /// Returns true if SnappShop API calls are allowed (Live mode).
    /// </summary>
    public static bool IsApiCallAllowed => CurrentMode == RunMode.Live;

    /// <summary>
    /// Validates that API calls are allowed.
    /// Throws InvalidOperationException if in QA mode.
    /// </summary>
    /// <param name="operation">Description of the operation being attempted.</param>
    public static void ValidateApiCall(string operation)
    {
        if (!IsApiCallAllowed)
        {
            var msg = $"BLOCKED: SnappShop API call '{operation}' is not allowed in QA mode. " +
                      $"Current mode: {CurrentMode}. This is a safety guard to prevent accidental updates.";
            Log.Error("SnappShopApiGuard: {Message}", msg);
            throw new InvalidOperationException(msg);
        }
    }

    /// <summary>
    /// Logs a warning if API call would be blocked but doesn't throw.
    /// Use for diagnostic purposes.
    /// </summary>
    public static bool WouldBlock(string operation)
    {
        if (!IsApiCallAllowed)
        {
            Log.Warning("SnappShopApiGuard: Operation '{Operation}' would be BLOCKED (QA mode)", operation);
            return true;
        }
        return false;
    }
}
