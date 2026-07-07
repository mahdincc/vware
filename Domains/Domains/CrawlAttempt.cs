using System;
using Domains.Enums;

namespace Domains
{
    /// <summary>
    /// Records each individual URL crawl attempt.
    /// Replaces CrawlerPages + CrawlerNormalizedItems with a single table
    /// that stores extracted JSON instead of raw HTML.
    /// </summary>
    public class CrawlAttempt
    {
        public long Id { get; set; }

        public Guid RunId { get; set; }

        public string SupplierKey { get; set; } = string.Empty;

        public string TargetUrl { get; set; } = string.Empty;

        public Guid? VariantId { get; set; }

        /// <summary>
        /// "OK", "NotFound", "ParseFailed", "Timeout", "HttpError"
        /// </summary>
        public string Status { get; set; } = string.Empty;

        public int? HttpStatus { get; set; }

        public string? ErrorMessage { get; set; }

        /// <summary>
        /// Extracted product data as JSON (NOT raw HTML).
        /// </summary>
        public string? ExtractedDataJson { get; set; }

        public DateTime AttemptedAtUtc { get; set; }

        public int? DurationMs { get; set; }

        public virtual CrawlerRun? Run { get; set; }
    }
}
