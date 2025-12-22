using System;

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

        public int MaxConcurrentShops { get; set; } = 1;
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
