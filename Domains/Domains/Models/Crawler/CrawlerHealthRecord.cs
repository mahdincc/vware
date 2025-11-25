using System;

namespace Domains.Models.Crawler
{
    public class CrawlerHealthRecord
    {
        public DateTime RunAt { get; set; }
        public string Provider { get; set; } = string.Empty;
        public int TotalUrls { get; set; }
        public int Success { get; set; }
        public int NoStock { get; set; }
        public int ParseErrors { get; set; }
        public int HttpErrors { get; set; }
        public int NoSupplierPrice { get; set; }
        public double AvgDurationMs { get; set; }
        public bool IsHealthy { get; set; }
        public string? MainError { get; set; }
    }
}
