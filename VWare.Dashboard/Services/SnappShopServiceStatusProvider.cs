using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using VWare.Dashboard.Models;

namespace VWare.Dashboard.Services
{
    public class SnappShopServiceStatusProvider : HttpServiceStatusProvider
    {
        public SnappShopServiceStatusProvider(
            IOptions<DashboardServiceOptions> options,
            IHttpClientFactory httpClientFactory,
            ILogger<SnappShopServiceStatusProvider> logger)
            : base("VWare.SnappShop.Service", options.Value.SnappShopService, httpClientFactory, logger)
        {
        }
    }
}
