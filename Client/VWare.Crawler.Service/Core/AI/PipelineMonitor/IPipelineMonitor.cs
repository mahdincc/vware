namespace VWare.Crawler.Service.Core.AI.PipelineMonitor;

/// <summary>
/// Interface for AI-powered Pipeline Monitor service.
/// رابط سرویس مانیتورینگ هوشمند پایپلاین
/// </summary>
public interface IPipelineMonitor
{
    /// <summary>
    /// Whether the monitor is configured and ready.
    /// </summary>
    bool IsConfigured { get; }

    /// <summary>
    /// Run a full pipeline health analysis.
    /// تحلیل کامل سلامت پایپلاین
    /// </summary>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>Full analysis result including health status, issues, and recommendations.</returns>
    Task<PipelineAnalysisResult> AnalyzePipelineHealthAsync(
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Analyze specific service runs.
    /// تحلیل اجراهای یک سرویس خاص
    /// </summary>
    /// <param name="serviceName">Service name: "crawler" or "calculator".</param>
    /// <param name="sampleSize">Number of recent runs to analyze.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>Analysis result scoped to the specified service.</returns>
    Task<PipelineAnalysisResult> AnalyzeServiceRunsAsync(
        string serviceName,
        int sampleSize = 5,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Trace a specific item through the entire pipeline.
    /// ردیابی یک آیتم خاص در کل پایپلاین
    /// </summary>
    /// <param name="itemIdentifier">Item identifier (VariantKey, NormalizedHash, URL, SKU, or SnappShopProductId).</param>
    /// <param name="maxResults">Maximum number of results per stage query.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>Trace result showing the item's journey through all 5 pipeline stages.</returns>
    Task<ItemTraceResult> TraceItemThroughPipelineAsync(
        string itemIdentifier,
        int maxResults = 10,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Get recent analysis results.
    /// دریافت نتایج تحلیل‌های اخیر
    /// </summary>
    /// <param name="count">Maximum number of recent analyses to return.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>List of recent analysis results ordered by date descending.</returns>
    Task<IReadOnlyList<PipelineAnalysisResult>> GetRecentAnalysesAsync(
        int count = 10,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Get current pipeline status summary.
    /// وضعیت فعلی پایپلاین
    /// </summary>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>Current status summary including service health and active runs.</returns>
    Task<PipelineStatusSummary> GetCurrentStatusAsync(
        CancellationToken cancellationToken = default);
}
