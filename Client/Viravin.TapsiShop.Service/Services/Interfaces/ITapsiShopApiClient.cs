using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Viravin.TapsiShop.Service.Models.TapsiShop;

namespace Viravin.TapsiShop.Service.Services.Interfaces
{
    public interface ITapsiShopApiClient
    {
        Task<TapsiProductsResponse> GetProductsAsync(int page, int pageSize, CancellationToken cancellationToken = default);

        Task<IReadOnlyList<TapsiProductItem>> GetAllProductsAsync(int pageSize, CancellationToken cancellationToken = default);
    }
}
