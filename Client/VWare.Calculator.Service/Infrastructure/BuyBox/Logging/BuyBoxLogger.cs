using Serilog;
using Serilog.Events;

namespace VWare.Calculator.Service.Infrastructure.BuyBox.Logging;

/// <summary>
/// Centralized logging for BuyBox decisions using Serilog.
/// Logs structured properties for production auditing.
/// </summary>
public class BuyBoxLogger
{
    private static readonly Serilog.ILogger _logger = Log.ForContext("SourceContext", "BuyBoxDecision");

    /// <summary>
    /// Logs a BuyBox decision with structured properties.
    /// </summary>
    /// <param name="log">The decision log entry.</param>
    public void LogDecision(BuyBoxDecisionLog log)
    {
        var level = GetLogLevel(log.Status);

        _logger.Write(level,
            "BuyBox Decision: {ProductId}|{VariantKey} -> {Status} " +
            "[Cost={Cost:N0}, MinPrice={MinPrice:N0}, BuyBoxPrice={BuyBoxPrice:N0}, " +
            "Recommended={RecommendedPrice:N0}, Competitors={CompetitorCount}] " +
            "Reasons=[{ReasonCodes}]",
            log.ProductId,
            log.VariantKey,
            log.Status,
            log.Cost,
            log.MinPrice,
            log.BuyBoxPrice,
            log.RecommendedPrice,
            log.CompetitorCount,
            string.Join(", ", log.ReasonCodes));
    }

    /// <summary>
    /// Logs a BuyBox decision from a selection result.
    /// </summary>
    /// <param name="productId">Product ID.</param>
    /// <param name="variantKey">Variant key.</param>
    /// <param name="purchaseCost">Purchase cost.</param>
    /// <param name="result">Selection result.</param>
    /// <param name="capturedAt">Capture time.</param>
    public void LogDecision(
        string productId,
        string variantKey,
        decimal? purchaseCost,
        BuyBoxSelectionResult result,
        DateTimeOffset capturedAt)
    {
        var log = BuyBoxDecisionLog.FromResult(productId, variantKey, purchaseCost, result, capturedAt);
        LogDecision(log);
    }

    /// <summary>
    /// Logs a critical decision that requires immediate attention.
    /// </summary>
    /// <param name="log">The decision log entry.</param>
    /// <param name="additionalContext">Additional context message.</param>
    public void LogCriticalDecision(BuyBoxDecisionLog log, string additionalContext)
    {
        _logger.Warning(
            "CRITICAL BuyBox Decision: {ProductId}|{VariantKey} -> {Status}. Context: {Context}. " +
            "[Cost={Cost:N0}, MinPrice={MinPrice:N0}, BuyBoxPrice={BuyBoxPrice:N0}]",
            log.ProductId,
            log.VariantKey,
            log.Status,
            additionalContext,
            log.Cost,
            log.MinPrice,
            log.BuyBoxPrice);
    }

    /// <summary>
    /// Determines log level based on decision status.
    /// </summary>
    private static LogEventLevel GetLogLevel(string status)
    {
        return status switch
        {
            "Success" => LogEventLevel.Information,
            "VWareAlreadyWinner" => LogEventLevel.Information,
            "TieBreaker" => LogEventLevel.Information,
            "MinProfitViolation" => LogEventLevel.Warning,
            "NoOffers" => LogEventLevel.Warning,
            "NoMatchingOffers" => LogEventLevel.Warning,
            "NoMatchingVariants" => LogEventLevel.Warning,
            _ => LogEventLevel.Warning
        };
    }
}
