using System;

namespace VWare.Crawler.Service.Domain
{
    public sealed class CrawlerQaRow
    {
        public string SnappshopId { get; init; } = string.Empty;

        public string Hsin { get; init; } = string.Empty;

        public required string SupplierName { get; init; }

        public string Link { get; init; } = string.Empty;

        public string Color { get; init; } = string.Empty;

        public string Warranty { get; init; } = string.Empty;

        public decimal? Price { get; init; }

        public DateTimeOffset LastCrawledAtUtc { get; init; }

        public string StatusOrError { get; init; } = string.Empty;
    }
}
