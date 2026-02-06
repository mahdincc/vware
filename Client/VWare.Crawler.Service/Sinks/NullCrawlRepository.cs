using System.Threading;
using System.Threading.Tasks;
using Domains;
using VWare.Crawler.Service.Domain;
using VWare.Crawler.Service.Interfaces;

namespace VWare.Crawler.Service.Sinks
{
    public sealed class NullCrawlRepository : ICrawlRepository
    {
        public static readonly NullCrawlRepository Instance = new();

        public Task<CrawlerRun> StartRunAsync(CrawlRequest request, CancellationToken cancellationToken)
        {
            return Task.FromResult(new CrawlerRun());
        }

        public Task UpsertPageAsync(CrawlerRun run, CrawlFetchResult fetchResult, CrawlParseResult parseResult, CancellationToken cancellationToken)
        {
            return Task.CompletedTask;
        }

        public Task UpsertItemAsync(CrawlerRun run, CrawlFetchResult fetchResult, NormalizedOffer offer, CancellationToken cancellationToken)
        {
            return Task.CompletedTask;
        }

        public Task CompleteRunAsync(CrawlerRun run, CrawlRunSummary summary, CancellationToken cancellationToken)
        {
            return Task.CompletedTask;
        }

        public Task SaveKpiSnapshotAsync(CrawlRunKpiSnapshot snapshot, CancellationToken cancellationToken)
        {
            return Task.CompletedTask;
        }
    }
}
