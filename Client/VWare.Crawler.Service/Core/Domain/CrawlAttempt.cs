using System;
using VWare.Crawler.Service.Diagnostics;

namespace VWare.Crawler.Service.Domain
{
    public sealed class CrawlAttempt
    {
        public required CrawlTarget Target { get; init; }

        public required ShopRuntimeProfile ShopProfile { get; init; }

        public string? NormalizedLink { get; init; }

        public bool ShouldCrawl { get; init; } = true;

        public string? SkipReason { get; init; }

        public RobotSheetAttemptContext? RobotSheetContext { get; init; }

        public int AttemptIndex { get; set; }

        public long? DurationMs { get; set; }

        public long? QueuedMs { get; set; }

        public string UrlHash { get; init; } = Hashing.ComputeSha256(string.Empty);

        public string ResultKey => NormalizedLink ?? Target.Url;

        public static string ComputeUrlHash(string url)
        {
            if (string.IsNullOrWhiteSpace(url))
            {
                return Hashing.ComputeSha256(string.Empty);
            }

            return Hashing.ComputeSha256(url.Trim());
        }
    }
}
