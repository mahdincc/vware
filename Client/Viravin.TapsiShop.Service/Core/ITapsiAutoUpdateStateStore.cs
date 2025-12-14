using System.Threading;
using System.Threading.Tasks;

namespace Viravin.TapsiShop.Service.Core
{
    public interface ITapsiAutoUpdateStateStore
    {
        Task<TapsiAutoUpdateState> LoadAsync(CancellationToken cancellationToken = default);

        Task SaveAsync(TapsiAutoUpdateState state, CancellationToken cancellationToken = default);
    }
}
