using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using VWare.Dashboard.Models;

namespace VWare.Dashboard.Services
{
    public class SnappShopPanelSummaryProvider : HttpPanelSummaryProvider
    {
        public SnappShopPanelSummaryProvider(
            IOptions<DashboardPanelOptions> options,
            IHttpClientFactory httpClientFactory,
            ILogger<SnappShopPanelSummaryProvider> logger)
            : base("SnappShop", options.Value.SnappShop, httpClientFactory, logger)
        {
        }
    }
}
