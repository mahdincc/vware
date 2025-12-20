using VWare.Crawler.Service.Execution;

namespace VWare.Crawler.Service.Domain
{
    public sealed class CrawlExecutionContext
    {
        public required CrawlAttempt Attempt { get; init; }

        public required CrawlRetryPolicy RetryPolicy { get; init; }

        public required TimeSpan Timeout { get; init; }
    }
}
