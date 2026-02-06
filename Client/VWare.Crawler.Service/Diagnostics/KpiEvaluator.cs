using System;
using System.Collections.Generic;
using System.Text.Json;
using Domains;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using VWare.Crawler.Service.Configuration;
using VWare.Crawler.Service.Domain;

namespace VWare.Crawler.Service.Diagnostics
{
    public sealed class KpiEvaluator
    {
        private readonly KpiThresholdOptions _thresholds;
        private readonly ILogger<KpiEvaluator> _logger;

        public KpiEvaluator(
            IOptions<KpiThresholdOptions> thresholds,
            ILogger<KpiEvaluator> logger)
        {
            _thresholds = thresholds.Value;
            _logger = logger;
        }

        public CrawlRunKpiSnapshot Evaluate(
            CrawlRunSummary summary,
            CrawlPlan plan,
            QaExportStats qaStats,
            TimeSpan totalDuration,
            int shopCount)
        {
            var snapshot = new CrawlRunKpiSnapshot
            {
                Timestamp = DateTime.UtcNow,

                // KPI C1: Matching
                EligibleRows = plan.EligibleRowCount,
                MatchedVariants = summary.OkCount + summary.OutOfStockCount,
                UnmatchedVariants = plan.EligibleRowCount - (summary.OkCount + summary.OutOfStockCount),

                // KPI C2: Technical Errors
                TotalUrlsAttempted = summary.TotalPages,
                SuccessfulCrawls = summary.SuccessCount,
                FailedCrawls = summary.FailureCount,

                // KPI C3: Data Capture
                ItemsCrawled = summary.SuccessCount,
                ItemsPersisted = summary.PersistedTotal,

                // KPI C4: QA Export
                QaRowsExpected = qaStats.RowsExpected,
                QaRowsWritten = qaStats.RowsWritten,

                // Timing
                TotalDurationMs = (long)totalDuration.TotalMilliseconds,
                AvgTimePerShopMs = shopCount > 0
                    ? (long)(totalDuration.TotalMilliseconds / shopCount)
                    : 0
            };

            // Compute rates (avoid division by zero)
            snapshot.MatchRate = snapshot.EligibleRows > 0
                ? (decimal)snapshot.MatchedVariants / snapshot.EligibleRows
                : 1m;

            snapshot.ErrorRate = snapshot.TotalUrlsAttempted > 0
                ? (decimal)snapshot.FailedCrawls / snapshot.TotalUrlsAttempted
                : 0m;

            snapshot.PersistenceRate = snapshot.ItemsCrawled > 0
                ? (decimal)snapshot.ItemsPersisted / snapshot.ItemsCrawled
                : 1m;

            snapshot.QaAccuracy = snapshot.QaRowsExpected > 0
                ? (decimal)snapshot.QaRowsWritten / snapshot.QaRowsExpected
                : 1m;

            // Error breakdown
            snapshot.ErrorBreakdownJson = JsonSerializer.Serialize(new Dictionary<string, int>
            {
                ["HTTP"] = summary.FailureCount - summary.ParseFailedCount,
                ["Parse"] = summary.ParseFailedCount,
                ["Timeout"] = 0,
                ["NotFound_Color"] = summary.NotFoundColorCount,
                ["NotFound_Other"] = summary.NotFoundOtherCount
            });

            // Log threshold violations
            EvaluateThresholds(snapshot);

            return snapshot;
        }

        private void EvaluateThresholds(CrawlRunKpiSnapshot snapshot)
        {
            if (snapshot.MatchRate < _thresholds.MinMatchRate)
            {
                _logger.LogWarning(
                    "KPI C1 (MatchRate) below threshold: {Actual:F4} < {Threshold:F4}",
                    snapshot.MatchRate, _thresholds.MinMatchRate);
            }

            if (snapshot.ErrorRate > _thresholds.MaxErrorRate)
            {
                _logger.LogWarning(
                    "KPI C2 (ErrorRate) above threshold: {Actual:F4} > {Threshold:F4}",
                    snapshot.ErrorRate, _thresholds.MaxErrorRate);
            }

            if (snapshot.PersistenceRate < _thresholds.MinPersistenceRate)
            {
                _logger.LogWarning(
                    "KPI C3 (PersistenceRate) below threshold: {Actual:F4} < {Threshold:F4}",
                    snapshot.PersistenceRate, _thresholds.MinPersistenceRate);
            }

            if (snapshot.QaAccuracy < _thresholds.MinQaAccuracy)
            {
                _logger.LogWarning(
                    "KPI C4 (QaAccuracy) below threshold: {Actual:F4} < {Threshold:F4}",
                    snapshot.QaAccuracy, _thresholds.MinQaAccuracy);
            }

            _logger.LogInformation(
                "KPI Scorecard: C1_MatchRate={MatchRate:F4} C2_ErrorRate={ErrorRate:F4} C3_PersistenceRate={PersistenceRate:F4} C4_QaAccuracy={QaAccuracy:F4}",
                snapshot.MatchRate,
                snapshot.ErrorRate,
                snapshot.PersistenceRate,
                snapshot.QaAccuracy);
        }
    }
}
