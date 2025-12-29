namespace SnappshopLinkFiller.Models
{
    public sealed class PanelSyncResult
    {
        public int PanelTotal { get; init; }

        public int PanelUnique { get; init; }

        public int SheetUniqueIds { get; init; }

        public int MissingCount { get; init; }

        public int AppendedCount { get; init; }

        public bool DryRun { get; init; }

        public IReadOnlyList<NewSnappshopRow> MissingRows { get; init; } = Array.Empty<NewSnappshopRow>();

        public string? ErrorSummary { get; init; }
    }
}
