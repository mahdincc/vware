using System.Collections.Generic;

namespace VWare.Crawler.Service.Domain
{
    public sealed class FixtureMetadata
    {
        public string? Url { get; set; }

        public string? Kind { get; set; }

        public FixtureExpected? Expected { get; set; }

        public Dictionary<string, string>? Fields { get; set; }
    }

    public sealed class FixtureExpected
    {
        public string? Title { get; set; }

        public string? Brand { get; set; }

        public decimal? Price { get; set; }

        public string? Currency { get; set; }

        public string? StockStatus { get; set; }

        public string? VariantKey { get; set; }
    }
}
