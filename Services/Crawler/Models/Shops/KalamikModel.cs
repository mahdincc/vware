namespace Crawler.Models.Shops
{
    public class KalamikModel
    {
        public long Price { get; set; }

        public string Warranty { get; set; } = string.Empty;

        public int? WarrantyMonths { get; set; }

        public bool Blocked { get; set; }

        public bool Success { get; set; }

        public string? FailureReason { get; set; }
    }
}
