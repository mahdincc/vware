using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;

namespace TapsiShop.ItemCreator.Services
{
    public interface ICreatedItemsStore
    {
        Task<HashSet<long>> LoadAsync(CancellationToken cancellationToken = default);

        Task SaveAsync(HashSet<long> createdIds, CancellationToken cancellationToken = default);
    }
}
