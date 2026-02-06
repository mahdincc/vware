using System;
using Domains.SeedWork;

namespace Domains
{
    public class CrawlRunKpiSnapshot : Entity
    {
        public Guid CrawlRunId { get; set; }

        public DateTime Timestamp { get; set; }

        // KPI C1: SnappShop ID Matching
        public int EligibleRows { get; set; }
        public int MatchedVariants { get; set; }
        public int UnmatchedVariants { get; set; }
        public decimal MatchRate { get; set; }

        // KPI C2: Technical Errors
        public int TotalUrlsAttempted { get; set; }
        public int SuccessfulCrawls { get; set; }
        public int FailedCrawls { get; set; }
        public decimal ErrorRate { get; set; }
        public string? ErrorBreakdownJson { get; set; }

        // KPI C3: Data Capture
        public int ItemsCrawled { get; set; }
        public int ItemsPersisted { get; set; }
        public decimal PersistenceRate { get; set; }

        // KPI C4: QA Export
        public int QaRowsExpected { get; set; }
        public int QaRowsWritten { get; set; }
        public decimal QaAccuracy { get; set; }

        // Timing
        public long TotalDurationMs { get; set; }
        public long AvgTimePerShopMs { get; set; }
    }
}
