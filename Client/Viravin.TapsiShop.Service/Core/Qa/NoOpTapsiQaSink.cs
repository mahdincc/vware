using Serilog;

namespace Viravin.TapsiShop.Service.Core.Qa;

/// <summary>
/// No-op sink that does nothing. Used when QA sheet export is disabled
/// or credentials are not available.
/// </summary>
public sealed class NoOpTapsiQaSink : ITapsiQaSink
{
    private static readonly Serilog.ILogger _logger = Log.ForContext<NoOpTapsiQaSink>();

    public string Name => "NoOpTapsiQaSink";
    public TapsiRunMode Mode => TapsiRunMode.QA;

    public Task<TapsiSinkResult> SaveAsync(IReadOnlyList<TapsiQaRow> rows, CancellationToken ct = default)
    {
        _logger.Debug("{Sink}: Skipped {Count} rows (sink disabled or no credentials)", Name, rows.Count);
        return Task.FromResult(TapsiSinkResult.Ok(0));
    }
}
