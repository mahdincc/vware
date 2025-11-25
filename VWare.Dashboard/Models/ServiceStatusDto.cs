using System;

namespace VWare.Dashboard.Models
{
    /// <summary>
    /// Lightweight status projection for any monitored service.
    /// </summary>
    public class ServiceStatusDto
    {
        public string Name { get; set; } = string.Empty;
        public bool IsConfigured { get; set; }
        public bool IsHealthy { get; set; }
        public DateTime? LastRunUtc { get; set; }
        public DateTime? LastSuccessUtc { get; set; }
        public DateTime? LastErrorUtc { get; set; }
        public int? PendingJobs { get; set; }
        public int? ErrorCountLast24Hours { get; set; }
        public string? Notes { get; set; }
    }
}
