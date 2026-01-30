using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace VWare.Crawler.Service.Core.AI.PipelineMonitor;

/// <summary>
/// Background service that periodically runs pipeline health analysis.
/// سرویس پس‌زمینه برای اجرای دوره‌ای تحلیل سلامت پایپلاین
/// </summary>
public sealed class PipelineMonitorBackgroundService : BackgroundService
{
    private readonly IPipelineMonitor _monitor;
    private readonly PipelineMonitorOptions _options;
    private readonly ILogger<PipelineMonitorBackgroundService> _logger;

    public PipelineMonitorBackgroundService(
        IPipelineMonitor monitor,
        IOptions<PipelineMonitorOptions> options,
        ILogger<PipelineMonitorBackgroundService> logger)
    {
        _monitor = monitor;
        _options = options.Value;
        _logger = logger;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        if (!_options.Enabled)
        {
            _logger.LogInformation("Pipeline Monitor is disabled");
            return;
        }

        _logger.LogInformation(
            "Pipeline Monitor started. Interval: {Interval} min",
            _options.IntervalMinutes);

        // Wait before first run to let other services initialize
        await Task.Delay(TimeSpan.FromMinutes(2), stoppingToken);

        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                await RunAnalysisAsync(stoppingToken);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                break;
            }
            catch (Exception ex)
            {
                // IMPORTANT: Don't let the background service crash
                _logger.LogError(ex, "Pipeline Monitor analysis failed, will retry next interval");
            }

            try
            {
                await Task.Delay(TimeSpan.FromMinutes(_options.IntervalMinutes), stoppingToken);
            }
            catch (OperationCanceledException)
            {
                break;
            }
        }

        _logger.LogInformation("Pipeline Monitor stopped");
    }

    private async Task RunAnalysisAsync(CancellationToken cancellationToken)
    {
        if (!_monitor.IsConfigured)
        {
            _logger.LogWarning("Pipeline Monitor is not properly configured. Check GapGPT settings.");
            return;
        }

        _logger.LogInformation("Starting scheduled pipeline health analysis");

        var result = await _monitor.AnalyzePipelineHealthAsync(cancellationToken);

        LogAnalysisResult(result);

        // Handle alerts based on analysis
        if (result.OverallHealth == PipelineHealthStatus.Critical)
        {
            await HandleCriticalAlertAsync(result, cancellationToken);
        }
        else if (result.OverallHealth == PipelineHealthStatus.Warning)
        {
            await HandleWarningAlertAsync(result, cancellationToken);
        }
    }

    private void LogAnalysisResult(PipelineAnalysisResult result)
    {
        var logLevel = result.OverallHealth switch
        {
            PipelineHealthStatus.Critical => LogLevel.Error,
            PipelineHealthStatus.Warning => LogLevel.Warning,
            _ => LogLevel.Information
        };

        _logger.Log(logLevel,
            "Pipeline analysis complete. Health={Health}, Issues={IssueCount}, Duration={Duration}ms\nSummary: {Summary}",
            result.OverallHealth,
            result.Issues.Count,
            result.AnalysisDurationMs,
            result.Summary);

        foreach (var issue in result.Issues.Where(i => i.Severity >= IssueSeverity.High))
        {
            _logger.LogWarning(
                "Pipeline Issue [{Severity}] {Stage}: {Title}\n{Description}\nSuggested Fix: {Fix}",
                issue.Severity,
                issue.AffectedStage,
                issue.Title,
                issue.Description,
                issue.SuggestedFix);
        }
    }

    private Task HandleCriticalAlertAsync(
        PipelineAnalysisResult result,
        CancellationToken cancellationToken)
    {
        _logger.LogError(
            "CRITICAL: Pipeline health is critical! Summary: {Summary}",
            result.Summary);

        if (_options.SendTelegramAlerts)
        {
            // TODO: VWare.TelegramBot.Sevice is a separate process.
            //       To send alerts, either:
            //       1. Call a shared HTTP endpoint on TelegramBot service
            //       2. Write to a shared DB table that TelegramBot polls
            //       3. Use a message queue (RabbitMQ / Redis pub-sub)
            _logger.LogWarning(
                "Telegram alert not yet integrated. Critical issues={Count}",
                result.Issues.Count(i => i.Severity >= IssueSeverity.High));
        }

        return Task.CompletedTask;
    }

    private Task HandleWarningAlertAsync(
        PipelineAnalysisResult result,
        CancellationToken cancellationToken)
    {
        _logger.LogWarning(
            "Pipeline health warning. Issues={Count}, Summary: {Summary}",
            result.Issues.Count,
            result.Summary);

        return Task.CompletedTask;
    }
}
