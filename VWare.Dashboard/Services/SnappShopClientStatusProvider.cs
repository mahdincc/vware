using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using VWare.Dashboard.Models;

namespace VWare.Dashboard.Services
{
    public class SnappShopClientStatusProvider : HttpServiceStatusProvider
    {
        public SnappShopClientStatusProvider(
            IOptions<DashboardServiceOptions> options,
            IHttpClientFactory httpClientFactory,
            ILogger<SnappShopClientStatusProvider> logger)
            : base("VWare.SnappShop.Client", options.Value.SnappShopClient, httpClientFactory, logger)
        {
        }
    }
}
