using VWare.Crawler.Service.Execution;

namespace VWare.Crawler.Service.Domain
{
    public sealed class CrawlRunSummary
    {
        public int TotalPages { get; set; }

        public int SuccessCount { get; set; }

        public int FailureCount { get; set; }

        // Color match statistics (R5)
        public int TotalAttempts { get; set; }
        public int OkCount { get; set; }
        public int NotFoundColorCount { get; set; }
        public int NotFoundOtherCount { get; set; }
        public int ParseFailedCount { get; set; }
        public int OutOfStockCount { get; set; }
        public int DuplicateSkippedCount { get; set; }
        public int NotSupportedCount { get; set; }

        // Color match type breakdown
        public int MatchedByCanonical { get; set; }
        public int MatchedByAlias { get; set; }
        public int MatchedByContains { get; set; }
        public int MatchedByTokenOverlap { get; set; }
        public int MatchedByFallback { get; set; }

        // Persistence statistics
        public int PersistedTotal { get; set; }
        public int PersistedWithPrice { get; set; }
        public int PersistedStatusOk { get; set; }

        /// <summary>
        /// Increment color match counter based on match type.
        /// </summary>
        public void IncrementColorMatch(ColorMatchType matchType)
        {
            switch (matchType)
            {
                case ColorMatchType.Canonical:
                    MatchedByCanonical++;
                    break;
                case ColorMatchType.Alias:
                    MatchedByAlias++;
                    break;
                case ColorMatchType.Contains:
                    MatchedByContains++;
                    break;
                case ColorMatchType.TokenOverlap:
                    MatchedByTokenOverlap++;
                    break;
                case ColorMatchType.Fallback:
                    MatchedByFallback++;
                    break;
            }
        }

        /// <summary>
        /// Generate summary string for logging.
        /// </summary>
        public string ToLogString()
        {
            return $"TotalAttempts={TotalAttempts}, OK={OkCount}, " +
                   $"NotFound(Color)={NotFoundColorCount}, NotFound(Other)={NotFoundOtherCount}, " +
                   $"ParseFailed={ParseFailedCount}, OutOfStock={OutOfStockCount}, " +
                   $"DuplicateSkipped={DuplicateSkippedCount}, NotSupported={NotSupportedCount}, " +
                   $"ColorMatch[Canonical={MatchedByCanonical}, Alias={MatchedByAlias}, " +
                   $"Contains={MatchedByContains}, TokenOverlap={MatchedByTokenOverlap}, Fallback={MatchedByFallback}], " +
                   $"Persisted[Total={PersistedTotal}, WithPrice={PersistedWithPrice}, StatusOK={PersistedStatusOk}]";
        }
    }
}
