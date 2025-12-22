using System;

namespace VWare.Crawler.Service.Domain
{
    public sealed record CrawlersQaRecord
    {
        public DateTimeOffset RecordedAtUtc { get; init; }

        public string CorrelationId { get; init; } = string.Empty;

        public string RunId { get; init; } = string.Empty;

        public string Environment { get; init; } = string.Empty;

        public string Source { get; init; } = string.Empty;

        public string Shop { get; init; } = string.Empty;

        public string Method { get; init; } = string.Empty;

        public string Url { get; init; } = string.Empty;

        public string UrlHash { get; init; } = string.Empty;

        public string Host { get; init; } = string.Empty;

        public string SKU { get; init; } = string.Empty;

        public string VariantKey { get; init; } = string.Empty;

        public string ColorRequested { get; init; } = string.Empty;

        public int? WarrantyMonthsRequested { get; init; }

        public string QaVariantMatchStatus { get; init; } = string.Empty;

        public int? AttemptNo { get; init; }

        public int? MaxAttempts { get; init; }

        public long? DurationMs { get; init; }

        public long? QueuedMs { get; init; }

        public double? DelaySeconds { get; init; }

        public int? HttpStatus { get; init; }

        public string ErrorCode { get; init; } = string.Empty;

        public string ErrorType { get; init; } = string.Empty;

        public string ErrorMessageShort { get; init; } = string.Empty;

        public string BlockedHint { get; init; } = string.Empty;

        public string Outcome { get; init; } = string.Empty;

        public decimal? PriceRaw { get; init; }

        public string PriceCurrency { get; init; } = string.Empty;

        public string PriceType { get; init; } = string.Empty;

        public string Stock { get; init; } = string.Empty;

        public string Title { get; init; } = string.Empty;

        public string ParseVersion { get; init; } = string.Empty;

        public string DbWrite { get; init; } = string.Empty;

        public string DbKey { get; init; } = string.Empty;

        public string QaWrite { get; init; } = string.Empty;

        public string Notes { get; init; } = string.Empty;

        public string SnappshopId { get; init; } = string.Empty;

        public string Hsin { get; init; } = string.Empty;

        public DateTimeOffset? LastCrawledAtUtc { get; init; }
    }
}
