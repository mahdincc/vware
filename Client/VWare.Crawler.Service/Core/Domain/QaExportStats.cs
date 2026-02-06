namespace VWare.Crawler.Service.Domain
{
    public sealed class QaExportStats
    {
        public int RowsExpected { get; init; }
        public int RowsWritten { get; init; }
        public int RowsFailed { get; init; }
        public int RowsSpilled { get; init; }
    }
}
