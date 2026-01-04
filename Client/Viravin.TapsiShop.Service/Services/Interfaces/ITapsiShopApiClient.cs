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
        
        // Sends a batch update request to TapsiShop. Returns deserialized result or null on failure.
        Task<Viravin.TapsiShop.Service.Core.TapsiApiResponse<Domains.ViewModels.TapsiShop.TapsiResultViewModel>> UpdateProductsAsync(
            Domains.ViewModels.TapsiShop.TapsiProductViewModel tapsiProduct,
            CancellationToken cancellationToken = default);
    }
}
