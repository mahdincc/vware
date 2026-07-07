using System.Collections.Generic;
using VWare.Crawler.Service.Interfaces;

namespace VWare.Crawler.Service.Domain
{
    public sealed class CrawlPlan
    {
        public required CrawlRunRequest Request { get; init; }

        public required IReadOnlyList<CrawlAttempt> Attempts { get; init; }

        public required IResultSink ResultSink { get; init; }

        /// <summary>
        /// Total RDM rows with a non-empty SnappShopId, set during plan building.
        /// Used for KPI C1 (SnappShop ID Matching) calculation.
        /// </summary>
        public int EligibleRowCount { get; set; }
    }
}
