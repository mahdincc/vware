using System;
using Domains.Enums;

namespace VWare.Crawler.Service.Domain
{
    /// <summary>
    /// DTO bridging the crawl pipeline's internal AttemptResult
    /// to the new canonical schema persisters.
    /// </summary>
    public sealed class NewSchemaInput
    {
        public required Shop Shop { get; init; }

        public required string SupplierUrl { get; init; }

        public string? ColorKey { get; init; }

        public string? ColorDisplay { get; init; }

        public int? WarrantyMonths { get; init; }

        public string? WarrantyDisplay { get; init; }

        public decimal? Price { get; init; }

        public decimal? PriceWithDiscount { get; init; }

        public string? Currency { get; init; }

        public required string StatusCode { get; init; }

        public string? StatusDetail { get; init; }

        public string? StockStatus { get; init; }

        public string? Title { get; init; }

        public string? TitleEn { get; init; }

        public string? Brand { get; init; }

        public string? Category { get; init; }

        public string? Seller { get; init; }

        /// <summary>
        /// External identifier from SnappShop (used as VendorKey for VWareProduct).
        /// </summary>
        public string? VendorKey { get; init; }

        public string? EvidenceHash { get; init; }

        public DateTimeOffset CapturedAtUtc { get; init; }

        public Guid CrawlerRunId { get; init; }
    }
}
