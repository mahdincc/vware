using System.Threading;
using System.Threading.Tasks;
using Domains;
using VWare.Crawler.Service.Domain;

namespace VWare.Crawler.Service.Interfaces
{
    public interface ICrawlRepository
    {
        Task<CrawlerRun> StartRunAsync(CrawlRequest request, CancellationToken cancellationToken);

        Task UpsertPageAsync(CrawlerRun run, CrawlFetchResult fetchResult, CrawlParseResult parseResult, CancellationToken cancellationToken);

        Task UpsertItemAsync(CrawlerRun run, CrawlFetchResult fetchResult, NormalizedOffer offer, CancellationToken cancellationToken);

        Task CompleteRunAsync(CrawlerRun run, CrawlRunSummary summary, CancellationToken cancellationToken);

        Task SaveKpiSnapshotAsync(CrawlRunKpiSnapshot snapshot, CancellationToken cancellationToken);
    }
}
