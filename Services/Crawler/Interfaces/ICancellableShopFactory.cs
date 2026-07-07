using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Domains.ViewModels;

namespace Crawler.Interfaces
{
    public interface ICancellableShopFactory
    {
        Task<List<ProductShopViewModel>> GetDataAsync(string url, CancellationToken cancellationToken);
    }
}
