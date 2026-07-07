using Microsoft.AspNetCore.Mvc;
using VWare.Crawler.Service.Core.AI.PipelineMonitor;

namespace VWare.Crawler.Service.Controllers;

/// <summary>
/// API endpoints for AI-powered Pipeline Monitoring.
/// اندپوینت‌های مانیتورینگ هوشمند پایپلاین
/// </summary>
[ApiController]
[Route("api/[controller]")]
public class PipelineMonitorController : ControllerBase
{
    private readonly IPipelineMonitor _monitor;
    private readonly ILogger<PipelineMonitorController> _logger;

    public PipelineMonitorController(
        IPipelineMonitor monitor,
        ILogger<PipelineMonitorController> logger)
    {
        _monitor = monitor;
        _logger = logger;
    }

    /// <summary>
    /// Get current pipeline status summary.
    /// دریافت خلاصه وضعیت فعلی پایپلاین
    /// </summary>
    [HttpGet("status")]
    [ProducesResponseType(typeof(PipelineStatusSummary), StatusCodes.Status200OK)]
    public async Task<ActionResult<PipelineStatusSummary>> GetStatus(CancellationToken cancellationToken)
    {
        var status = await _monitor.GetCurrentStatusAsync(cancellationToken);
        return Ok(status);
    }

    /// <summary>
    /// Run a full pipeline health analysis using AI.
    /// اجرای تحلیل کامل سلامت پایپلاین با هوش مصنوعی
    /// </summary>
    [HttpPost("analyze")]
    [ProducesResponseType(typeof(PipelineAnalysisResult), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status503ServiceUnavailable)]
    public async Task<ActionResult<PipelineAnalysisResult>> AnalyzePipeline(CancellationToken cancellationToken)
    {
        if (!_monitor.IsConfigured)
        {
            return StatusCode(503, new { error = "Pipeline Monitor is not configured. Check GapGPT settings." });
        }

        _logger.LogInformation("Manual pipeline analysis requested");
        var result = await _monitor.AnalyzePipelineHealthAsync(cancellationToken);
        return Ok(result);
    }

    /// <summary>
    /// Analyze a specific service's recent runs.
    /// تحلیل اجراهای اخیر یک سرویس خاص
    /// </summary>
    /// <param name="serviceName">Service name: "crawler" or "calculator".</param>
    /// <param name="sampleSize">Number of recent runs to analyze (default: 5).</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    [HttpPost("analyze/{serviceName}")]
    [ProducesResponseType(typeof(PipelineAnalysisResult), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    public async Task<ActionResult<PipelineAnalysisResult>> AnalyzeService(
        string serviceName,
        [FromQuery] int sampleSize = 5,
        CancellationToken cancellationToken = default)
    {
        if (!_monitor.IsConfigured)
        {
            return StatusCode(503, new { error = "Pipeline Monitor is not configured." });
        }

        var validServices = new[] { "crawler", "calculator" };
        if (!validServices.Contains(serviceName.ToLowerInvariant()))
        {
            return BadRequest(new { error = $"Invalid service. Must be one of: {string.Join(", ", validServices)}" });
        }

        _logger.LogInformation("Service analysis requested for {Service}", serviceName);
        var result = await _monitor.AnalyzeServiceRunsAsync(serviceName, sampleSize, cancellationToken);
        return Ok(result);
    }

    /// <summary>
    /// Trace an item through the entire pipeline.
    /// ردیابی یک آیتم در کل پایپلاین
    /// </summary>
    /// <param name="itemIdentifier">Item identifier (VariantKey, NormalizedHash, URL, SKU, or SnappShopProductId).</param>
    /// <param name="maxResults">Maximum number of results per stage query (default: 10).</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    [HttpGet("trace/{itemIdentifier}")]
    [ProducesResponseType(typeof(ItemTraceResult), StatusCodes.Status200OK)]
    public async Task<ActionResult<ItemTraceResult>> TraceItem(
        string itemIdentifier,
        [FromQuery] int maxResults = 10,
        CancellationToken cancellationToken = default)
    {
        if (!_monitor.IsConfigured)
        {
            return StatusCode(503, new { error = "Pipeline Monitor is not configured." });
        }

        _logger.LogInformation("Item trace requested for {Item}", itemIdentifier);
        var result = await _monitor.TraceItemThroughPipelineAsync(itemIdentifier, maxResults, cancellationToken);
        return Ok(result);
    }

    /// <summary>
    /// Get recent analysis history.
    /// دریافت تاریخچه تحلیل‌های اخیر
    /// </summary>
    /// <param name="count">Maximum number of recent analyses to return (default: 10).</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    [HttpGet("history")]
    [ProducesResponseType(typeof(IReadOnlyList<PipelineAnalysisResult>), StatusCodes.Status200OK)]
    public async Task<ActionResult<IReadOnlyList<PipelineAnalysisResult>>> GetHistory(
        [FromQuery] int count = 10,
        CancellationToken cancellationToken = default)
    {
        var history = await _monitor.GetRecentAnalysesAsync(count, cancellationToken);
        return Ok(history);
    }

    /// <summary>
    /// Check if the monitor is configured and ready.
    /// بررسی آماده بودن مانیتور
    /// </summary>
    [HttpGet("ready")]
    [ProducesResponseType(typeof(ReadinessResponse), StatusCodes.Status200OK)]
    public ActionResult<ReadinessResponse> CheckReadiness()
    {
        return Ok(new ReadinessResponse
        {
            IsConfigured = _monitor.IsConfigured,
            Message = _monitor.IsConfigured 
                ? "Pipeline Monitor is ready" 
                : "Pipeline Monitor is not configured. Ensure GapGPT is enabled and API key is set."
        });
    }
}

public record ReadinessResponse
{
    public bool IsConfigured { get; init; }
    public string Message { get; init; } = "";
}
