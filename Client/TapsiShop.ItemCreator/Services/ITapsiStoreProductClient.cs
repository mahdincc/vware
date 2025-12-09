using System.Threading;
using System.Threading.Tasks;
using TapsiShop.ItemCreator.Models;

namespace TapsiShop.ItemCreator.Services
{
    public interface ITapsiStoreProductClient
    {
        Task<TapsiStoreProductsPage?> GetProductsPageAsync(
            string storeId,
            int pageNumber,
            int pageSize,
            CancellationToken cancellationToken = default);
    }
}
