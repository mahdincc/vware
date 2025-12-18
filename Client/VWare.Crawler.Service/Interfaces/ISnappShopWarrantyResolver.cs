using System.Threading;
using System.Threading.Tasks;
using VWare.Crawler.Service.Orchestration;

namespace VWare.Crawler.Service.Interfaces
{
    public interface ISnappShopWarrantyResolver
    {
        Task<WarrantyResolution> ResolveAsync(
            string? snappShopId,
            string? snappShopLink,
            string? color,
            bool allowApiFallback,
            CancellationToken cancellationToken);
    }
}
