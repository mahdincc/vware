using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Viravin.TapsiShop.Service.Core.Models;

namespace Viravin.TapsiShop.Service.Core
{
    public interface ITapsiSupplierPriceProvider
    {
        Task<SupplierPriceResult?> GetSupplierPriceAsync(
            string sku,
            IReadOnlyList<object>? sheetRow = null,
            CancellationToken cancellationToken = default);
    }
}
