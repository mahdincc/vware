using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using VWare.Crawler.Service.Domain;

namespace VWare.Crawler.Service.Interfaces
{
    public interface ICrawlerQaExporter
    {
        Task BeginRunAsync(CrawlRequest request, CancellationToken cancellationToken);

        Task WriteCrawlersQaRowAsync(CrawlersQaRecord record, CancellationToken cancellationToken);

        Task WriteRowsAsync(IReadOnlyList<CrawlerQaRow> rows, CancellationToken cancellationToken);

        Task EndRunAsync(CrawlRunSummary summary, CancellationToken cancellationToken);

        /// <summary>
        /// Returns export statistics for KPI C4 evaluation.
        /// </summary>
        QaExportStats GetExportStats();
    }
}
