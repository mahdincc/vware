using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using VWare.Dashboard.Models;

namespace VWare.Dashboard.Services
{
    public class TapsiShopStatusProvider : HttpServiceStatusProvider
    {
        public TapsiShopStatusProvider(
            IOptions<DashboardServiceOptions> options,
            IHttpClientFactory httpClientFactory,
            ILogger<TapsiShopStatusProvider> logger)
            : base("Viravin.TapsiShop.Service", options.Value.TapsiShop, httpClientFactory, logger)
        {
        }
    }
}
