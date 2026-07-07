using System.Threading;
using System.Threading.Tasks;

namespace Viravin.TapsiShop.Service.Services.Interfaces
{
    public interface ITapsiProductsSyncService
    {
        Task SyncProductsToRobotSheetAsync(CancellationToken cancellationToken = default);
    }
}
