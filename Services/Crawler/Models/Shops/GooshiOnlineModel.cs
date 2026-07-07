namespace Crawler.Models.Shops
{
    public class GooshiOnlineModel
    {
        public string VariantKey { get; set; } = string.Empty;
        public string Color { get; set; }
        public string Warranty { get; set; }
        public string? PartNumber { get; set; }
        public long Price { get; set; }
        public long ComparePrice { get; set; }
        public int Discount { get; set; }
        public bool InStock { get; set; }
        public string? ProductId { get; set; }
    }
}
