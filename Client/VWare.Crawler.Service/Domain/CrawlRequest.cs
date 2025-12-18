using Domains.Enums;

namespace VWare.Crawler.Service.Domain
{
    public enum CrawlSource
    {
        Live = 0,
        Fixtures = 1
    }

    public sealed class CrawlRequest
    {
        public required Shop Shop { get; init; }

        public CrawlSource Source { get; init; } = CrawlSource.Live;

        public int Max { get; init; } = 50;

        public string? Variants { get; init; }

        public bool UseDb { get; init; } = true;

        public string? OutputPath { get; init; }

        public string? FixturesPath { get; init; }

        public string? ConnectionString { get; init; }

        public string? RunKey { get; init; }
    }
}
