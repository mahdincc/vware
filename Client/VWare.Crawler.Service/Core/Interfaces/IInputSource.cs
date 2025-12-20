using System.Threading;
using System.Threading.Tasks;
using VWare.Crawler.Service.Domain;

namespace VWare.Crawler.Service.Interfaces
{
    public interface IInputSource
    {
        CrawlSource Source { get; }

        Task<CrawlPlan> BuildPlanAsync(CrawlRunRequest request, CancellationToken cancellationToken);
    }
}
