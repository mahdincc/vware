using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using VWare.Crawler.Service.Domain;

namespace VWare.Crawler.Service.Interfaces
{
    public interface IResultSink
    {
        Task BeginRunAsync(CrawlPlan plan, CancellationToken cancellationToken);

        Task OnAttemptCompletedAsync(
            CrawlPlan plan,
            CrawlAttempt attempt,
            CrawlParseResult parseResult,
            CancellationToken cancellationToken);

        Task EndRunAsync(
            CrawlPlan plan,
            IReadOnlyDictionary<(Domains.Enums.Shop Shop, string Link), CrawlParseResult> crawlResults,
            IReadOnlyDictionary<Domains.Enums.Shop, CrawlRunSummary> summaries,
            CancellationToken cancellationToken);
    }
}
