using System;
using System.Collections.Generic;
using Domains.Enums;
using Domains.Models.Crawler;

namespace VWare.Crawler.Service.Configuration
{
    public sealed class CrawlerServiceSettings
    {
        public string Source { get; set; } = "Live";

        public string? FixturesPath { get; set; }

        public int? Max { get; set; }

        public bool UseDb { get; set; } = true;

        public string? OutputPath { get; set; }

        public string? Variants { get; set; }

        public int AttemptTimeoutSeconds { get; set; } = 60;

        public RetryPolicyOptions RetryPolicy { get; set; } = new();

        public ThrottleOptions Throttling { get; set; } = new();

        public Dictionary<string, ShopCrawlProfile> Shops { get; set; } = new(StringComparer.OrdinalIgnoreCase);
    }

    public sealed class ShopCrawlProfile
    {
        public bool Enabled { get; set; } = true;

        public List<string> Seeds { get; set; } = new();

        public CrawlerMethod Method { get; set; } = CrawlerMethod.HtmlAgilityPack;

        public decimal DelaySeconds { get; set; } = 0.5m;

        public int RepeatCount { get; set; } = 3;

        public int BatchSize { get; set; } = 1;

        public int? MaxConcurrency { get; set; }

        public int? MinDelayMs { get; set; }

        public string? UserAgent { get; set; }

        public RetryPolicyOptions? RetryPolicy { get; set; }

        public CrawlerOptions ToCrawlerOptions()
        {
            return new CrawlerOptions
            {
                Method = Method,
                Delay = DelaySeconds,
                RepeatCount = RepeatCount,
                BatchSizeForRunTasks = BatchSize
            };
        }
    }

    public sealed class RetryPolicyOptions
    {
        public int MaxAttempts { get; set; } = 3;

        public int BaseDelayMs { get; set; } = 500;

        public int MaxDelayMs { get; set; } = 5000;

        public int JitterMs { get; set; } = 250;
    }

    public sealed class ThrottleOptions
    {
        public int MinDelayMs { get; set; } = 0;

        public int MaxConcurrency { get; set; } = 1;
    }
}
