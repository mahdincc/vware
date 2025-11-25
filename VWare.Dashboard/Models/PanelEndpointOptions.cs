namespace VWare.Dashboard.Models
{
    /// <summary>
    /// Panel summary endpoints per marketplace.
    /// </summary>
    public class PanelEndpointOptions
    {
        public string? BaseUrl { get; set; }
        public string? SummaryPath { get; set; } = "/api/dashboard/panel-summary";
        public string? Notes { get; set; }
    }
}
