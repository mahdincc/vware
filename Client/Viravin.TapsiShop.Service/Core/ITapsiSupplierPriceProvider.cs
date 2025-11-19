using System.Threading;
using System.Threading.Tasks;

namespace Viravin.TapsiShop.Service.Core
{
    public interface ITapsiSupplierPriceProvider
    {
        Task<decimal?> GetMinSupplierPriceRialAsync(string sku, CancellationToken cancellationToken = default);
    }
}
