namespace SnappshopLinkFiller.Models
{
    public class RowModel
    {
        // Row identifier in Google Sheet (e.g., A2, row index, or custom ID).
        public string RowId { get; set; } = string.Empty;

        // Column I: Snappshop Edit Link
        public string? SnappshopEditLink { get; set; }

        // Column J: Snappshop Link (public product link)
        public string? SnappshopPublicLink { get; set; }
    }
}
