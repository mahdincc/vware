using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using TapsiShop.ItemCreator.Models;

namespace TapsiShop.ItemCreator.Services
{
    public interface ITapsiShopSearchClient
    {
        Task<IReadOnlyList<TapsiShopSearchProduct>> SearchAsync(
            TapsiShopSearchRequest request,
            CancellationToken cancellationToken = default);
    }
}
