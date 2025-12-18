using Domains.Enums;

namespace VWare.Crawler.Service.Domain
{
    public sealed class CrawlTarget
    {
        public required Shop Shop { get; init; }

        public required string Url { get; init; }

        public CrawlUrlKind UrlKind { get; init; } = CrawlUrlKind.Product;

        public string? FixturePath { get; init; }

        public FixtureMetadata? FixtureMetadata { get; init; }
    }
}
