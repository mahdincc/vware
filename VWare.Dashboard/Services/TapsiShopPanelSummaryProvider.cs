using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using VWare.Dashboard.Models;

namespace VWare.Dashboard.Services
{
    public class TapsiShopPanelSummaryProvider : HttpPanelSummaryProvider
    {
        public TapsiShopPanelSummaryProvider(
            IOptions<DashboardPanelOptions> options,
            IHttpClientFactory httpClientFactory,
            ILogger<TapsiShopPanelSummaryProvider> logger)
            : base("TapsiShop", options.Value.TapsiShop, httpClientFactory, logger)
        {
        }
    }
}
