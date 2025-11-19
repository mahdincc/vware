using System;

namespace Domains.Models.Calculator
{
    public class CrawlerProduct
    {
        public int Id { get; set; }
        public string SnappShopId { get; set; } = null!;
        public string? SnappShopColor { get; set; }
        public string? SnappShopName { get; set; }
        public string? ShopCode { get; set; }
        public DateTime CreatedAt { get; set; }
        public DateTime? UpdatedAt { get; set; }
    }

    public class CrawlerResultEntity
    {
        public long Id { get; set; }
        public int ProductId { get; set; }
        public string ShopName { get; set; } = null!;
        public string? Url { get; set; }
        public string? Color { get; set; }
        public bool? IsInBox { get; set; }
        public long? Price { get; set; }
        public long? PriceWithDiscount { get; set; }
        public decimal? DiscountPercent { get; set; }
        public bool IsSuccess { get; set; }
        public string? ErrorMessage { get; set; }
        public DateTime CrawledAt { get; set; }

        public CrawlerProduct? Product { get; set; }
    }
}
