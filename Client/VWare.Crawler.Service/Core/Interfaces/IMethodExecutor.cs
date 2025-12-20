using System.Threading;
using System.Threading.Tasks;
using VWare.Crawler.Service.Domain;

namespace VWare.Crawler.Service.Interfaces
{
public interface IMethodExecutor
{
    CrawlSource Source { get; }

    Task<CrawlParseResult> ExecuteAsync(CrawlExecutionContext context, CancellationToken cancellationToken);
}
}
