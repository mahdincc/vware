using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using VWare.Crawler.Service.Domain;
using VWare.Crawler.Service.Interfaces;

namespace VWare.Crawler.Service.Sinks
{
    public sealed class NullCrawlerQaExporter : ICrawlerQaExporter
    {
        public static readonly NullCrawlerQaExporter Instance = new();

        private NullCrawlerQaExporter()
        {
        }

        public Task BeginRunAsync(CrawlRequest request, CancellationToken cancellationToken) => Task.CompletedTask;

        public Task WriteCrawlersQaRowAsync(CrawlersQaRecord record, CancellationToken cancellationToken) => Task.CompletedTask;

        public Task WriteRowsAsync(IReadOnlyList<CrawlerQaRow> rows, CancellationToken cancellationToken) => Task.CompletedTask;

        public Task EndRunAsync(CrawlRunSummary summary, CancellationToken cancellationToken) => Task.CompletedTask;

        public QaExportStats GetExportStats() => new QaExportStats
        {
            RowsExpected = 0,
            RowsWritten = 0,
            RowsFailed = 0,
            RowsSpilled = 0
        };
    }
}
