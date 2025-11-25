namespace VWare.Dashboard.Models
{
    /// <summary>
    /// Configured HTTP endpoints for a monitored service.
    /// </summary>
    public class ServiceEndpointOptions
    {
        public string? BaseUrl { get; set; }
        public string? HealthPath { get; set; } = "/api/dashboard/status";
        public string? RunPath { get; set; } = "/api/dashboard/run";
        public string? JobsPath { get; set; }
        public string? Notes { get; set; }
    }
}
