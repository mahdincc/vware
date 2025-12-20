using System.Collections.Generic;
using VWare.Crawler.Service.Interfaces;

namespace VWare.Crawler.Service.Domain
{
    public sealed class CrawlPlan
    {
        public required CrawlRunRequest Request { get; init; }

        public required IReadOnlyList<CrawlAttempt> Attempts { get; init; }

        public required IResultSink ResultSink { get; init; }
    }
}
