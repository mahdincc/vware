using System.Threading;
using System.Threading.Tasks;
using VWare.Crawler.Service.Domain;

namespace VWare.Crawler.Service.Interfaces
{
    public interface ICrawlResultWriter
    {
        Task WriteAsync(CrawlLogEntry entry, CancellationToken cancellationToken);

        Task WriteSummaryAsync(CrawlSummaryLogEntry summary, CancellationToken cancellationToken);
    }
}
