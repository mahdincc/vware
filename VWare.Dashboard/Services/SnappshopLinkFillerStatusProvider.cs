using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using VWare.Dashboard.Models;

namespace VWare.Dashboard.Services
{
    public class SnappshopLinkFillerStatusProvider : HttpServiceStatusProvider
    {
        public SnappshopLinkFillerStatusProvider(
            IOptions<DashboardServiceOptions> options,
            IHttpClientFactory httpClientFactory,
            ILogger<SnappshopLinkFillerStatusProvider> logger)
            : base("SnappshopLinkFiller", options.Value.SnappshopLinkFiller, httpClientFactory, logger)
        {
        }
    }
}
