using System;
using System.ComponentModel.DataAnnotations;
using Domains.Enums;
using Domains.SeedWork;
using ShopEnum = Domains.Enums.Shop;

namespace Domains
{
    public class CrawlerNormalizedItem : Entity
    {
        [Required]
        public Guid CrawlerRunId { get; set; }

        public Guid? CrawlerPageId { get; set; }

        public ShopEnum SourceShop { get; set; }

        [Required]
        public string SourceUrl { get; set; } = string.Empty;

        public string? ExternalId { get; set; }

        public string? Title { get; set; }

        public string? Brand { get; set; }

        public string? Seller { get; set; }

        [Required]
        public string VariantKey { get; set; } = string.Empty;

        public string? VariantAttributesJson { get; set; }

        public decimal? Price { get; set; }

        public decimal? PriceWithDiscount { get; set; }

        public string? StockStatus { get; set; }

        public int? Quantity { get; set; }

        public string? Currency { get; set; }

        public DateTime CapturedAtUtc { get; set; }

        public string? RawHash { get; set; }

        [Required]
        public string NormalizedHash { get; set; } = string.Empty;

        public string? ParseWarningsJson { get; set; }

        public virtual CrawlerRun? CrawlerRun { get; set; }

        public virtual CrawlerPage? CrawlerPage { get; set; }
    }
}
