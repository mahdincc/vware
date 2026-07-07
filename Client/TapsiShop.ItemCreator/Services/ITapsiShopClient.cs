using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using TapsiShop.ItemCreator.Models;

namespace TapsiShop.ItemCreator.Services
{
    public interface ITapsiShopClient
    {
        Task<IReadOnlyList<TapsiShopSibling>> GetSimpleProductSiblingsAsync(
            string simpleProductId,
            CancellationToken cancellationToken = default);
    }
}
