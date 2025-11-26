using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;

namespace Viravin.TapsiShop.Service.Core
{
    public interface ITapsiSupplierPriceProvider
    {
        Task<decimal?> GetSupplierPriceRialAsync(
            string sku,
            IReadOnlyList<object>? sheetRow = null,
            CancellationToken cancellationToken = default);
    }
}
