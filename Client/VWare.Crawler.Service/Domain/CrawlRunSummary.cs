namespace VWare.Crawler.Service.Domain
{
    public sealed class CrawlRunSummary
    {
        public int TotalPages { get; set; }

        public int SuccessCount { get; set; }

        public int FailureCount { get; set; }
    }
}
