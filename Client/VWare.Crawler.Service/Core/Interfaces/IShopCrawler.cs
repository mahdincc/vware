using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Domains.Enums;
using VWare.Crawler.Service.Domain;

namespace VWare.Crawler.Service.Interfaces
{
    public interface IShopCrawler
    {
        Task<CrawlRunSummary> CrawlAsync(
            Shop shop,
            IReadOnlyList<CrawlAttempt> attempts,
            CrawlPlan plan,
            IDictionary<(Shop Shop, string Link), CrawlParseResult> crawlResults,
            IResultSink resultSink,
            CancellationToken cancellationToken,
            Action? onAttemptCompleted = null);
    }
}
