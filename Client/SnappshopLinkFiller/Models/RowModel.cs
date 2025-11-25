namespace SnappshopLinkFiller.Models
{
    public class RowModel
    {
        // Row identifier in Google Sheet (e.g., A2, row index, or custom ID).
        public string RowId { get; set; } = string.Empty;

        // Column L: 12-Snappshop Edit Link (remove)
        public string? SnappshopEditLink { get; set; }

        // Column M: 13-Snappshop Link (public product link)
        public string? SnappshopPublicLink { get; set; }
    }
}
