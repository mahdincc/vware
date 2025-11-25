using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using VWare.Dashboard.Models;

namespace VWare.Dashboard.Services
{
    public class CalculatorServiceStatusProvider : HttpServiceStatusProvider
    {
        public CalculatorServiceStatusProvider(
            IOptions<DashboardServiceOptions> options,
            IHttpClientFactory httpClientFactory,
            ILogger<CalculatorServiceStatusProvider> logger)
            : base("VWare.Calculator.Service", options.Value.CalculatorService, httpClientFactory, logger)
        {
        }
    }
}
