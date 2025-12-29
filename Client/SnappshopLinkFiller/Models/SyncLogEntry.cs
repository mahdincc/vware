namespace SnappshopLinkFiller.Models
{
    public sealed class SyncLogEntry
    {
        public DateTimeOffset Timestamp { get; init; }

        public string VendorId { get; init; } = string.Empty;

        public int PanelTotal { get; init; }

        public int SheetUniqueIds { get; init; }

        public int MissingDetected { get; init; }

        public int Appended { get; init; }

        public int PublicLinkFilled { get; init; }

        public int PublicLinkFailures { get; init; }

        public string? ErrorSummary { get; init; }

        public IList<object> ToSheetRow()
        {
            return new List<object>
            {
                Timestamp.ToString("yyyy-MM-dd HH:mm:ss"),
                VendorId,
                PanelTotal,
                SheetUniqueIds,
                MissingDetected,
                Appended,
                PublicLinkFilled,
                PublicLinkFailures,
                ErrorSummary ?? string.Empty
            };
        }
    }
}
