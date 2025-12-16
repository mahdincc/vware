using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;

namespace Viravin.TapsiShop.Service.Core
{
    public interface ITapsiCatalogReader
    {
        Task<IReadOnlyDictionary<string, TapsiCatalogItem>> GetCurrentBySkuAsync(CancellationToken cancellationToken = default);
    }
}
