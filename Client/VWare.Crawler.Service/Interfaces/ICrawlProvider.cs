using System.Threading;
using System.Threading.Tasks;
using VWare.Crawler.Service.Domain;

namespace VWare.Crawler.Service.Interfaces
{
    public interface ICrawlProvider
    {
        Task<CrawlFetchResult> FetchAsync(CrawlTarget target, CancellationToken cancellationToken);
    }
}
