using System;
using System.Collections.Generic;
using System.Text.Json.Serialization;

namespace VWare.Crawler.Service.Domain
{
    public sealed class CrawlLogEntry
    {
        [JsonPropertyName("type")]
        public string Type { get; set; } = "item";

        [JsonPropertyName("shop")]
        public string Shop { get; set; } = string.Empty;

        [JsonPropertyName("url")]
        public string Url { get; set; } = string.Empty;

        [JsonPropertyName("urlKind")]
        public string UrlKind { get; set; } = "product";

        [JsonPropertyName("outcome")]
        public string Outcome { get; set; } = string.Empty;

        [JsonPropertyName("source")]
        public string Source { get; set; } = string.Empty;

        [JsonPropertyName("variantKey")]
        public string? VariantKey { get; set; }

        [JsonPropertyName("price")]
        public decimal? Price { get; set; }

        [JsonPropertyName("currency")]
        public string? Currency { get; set; }

        [JsonPropertyName("stockStatus")]
        public string? StockStatus { get; set; }

        [JsonPropertyName("errorType")]
        public string? ErrorType { get; set; }

        [JsonPropertyName("errorMessage")]
        public string? ErrorMessage { get; set; }

        [JsonPropertyName("rawHash")]
        public string? RawHash { get; set; }

        [JsonPropertyName("normalizedHash")]
        public string? NormalizedHash { get; set; }

        [JsonPropertyName("fixturePath")]
        public string? FixturePath { get; set; }

        [JsonPropertyName("parseWarnings")]
        public IReadOnlyList<string>? ParseWarnings { get; set; }

        [JsonPropertyName("timestamp")]
        public DateTimeOffset Timestamp { get; set; }
    }

    public sealed class CrawlSummaryLogEntry
    {
        [JsonPropertyName("type")]
        public string Type { get; set; } = "summary";

        [JsonPropertyName("total")]
        public int Total { get; set; }

        [JsonPropertyName("success")]
        public int Success { get; set; }

        [JsonPropertyName("failed")]
        public int Failed { get; set; }

        [JsonPropertyName("durationSeconds")]
        public double DurationSeconds { get; set; }

        [JsonPropertyName("timestamp")]
        public DateTimeOffset Timestamp { get; set; }
    }
}
