using System.Threading;
using System.Threading.Tasks;
using VWare.Crawler.Service.Domain;

namespace VWare.Crawler.Service.Interfaces
{
    public interface IPageParser
    {
        Task<CrawlParseResult> ParseAsync(CrawlFetchResult fetchResult, CancellationToken cancellationToken);
    }
}
