namespace VWare.Dashboard.Models
{
    /// <summary>
    /// Options for known services that the dashboard monitors.
    /// </summary>
    public class DashboardServiceOptions
    {
        public ServiceEndpointOptions SnappshopLinkFiller { get; set; } = new();
        public ServiceEndpointOptions TapsiShop { get; set; } = new();
        public ServiceEndpointOptions CalculatorService { get; set; } = new();
        public ServiceEndpointOptions SnappShopClient { get; set; } = new();
        public ServiceEndpointOptions SnappShopService { get; set; } = new();
    }
}
