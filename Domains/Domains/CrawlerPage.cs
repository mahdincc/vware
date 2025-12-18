using System;
using System.ComponentModel.DataAnnotations;
using Domains.Enums;
using Domains.SeedWork;
using ShopEnum = Domains.Enums.Shop;

namespace Domains
{
    public class CrawlerPage : Entity
    {
        [Required]
        public Guid CrawlerRunId { get; set; }

        public CrawlUrlKind UrlKind { get; set; }

        public ShopEnum SourceShop { get; set; }

        [Required]
        public string SourceUrl { get; set; } = string.Empty;

        public DateTime CapturedAtUtc { get; set; }

        public int? HttpStatusCode { get; set; }

        public string? ContentType { get; set; }

        public string? RawHtml { get; set; }

        public string? RawHash { get; set; }

        public CrawlErrorType ErrorType { get; set; }

        public string? ErrorMessage { get; set; }

        public string? ParseWarningsJson { get; set; }

        public string? FixturePath { get; set; }

        public virtual CrawlerRun? CrawlerRun { get; set; }
    }
}
