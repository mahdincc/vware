namespace SnappshopLinkFiller.Models
{
    public sealed class NewSnappshopRow
    {
        public string Category { get; set; } = string.Empty;

        public string Brand { get; set; } = string.Empty;

        public string Status { get; set; } = "new";

        public string SnappshopId { get; set; } = string.Empty;

        public string? SnappshopProductCode { get; set; }

        public string? SnappshopName { get; set; }

        public string? SnappshopEditLink { get; set; }

        public string? SnappshopLink { get; set; }

        public string SnappshopColor { get; set; } = string.Empty;

        public string SnappshopGuarantee { get; set; } = string.Empty;

        public IList<object> ToSheetRow()
        {
            return new List<object>
            {
                string.Empty,
                string.Empty,
                Category ?? string.Empty,
                Brand ?? string.Empty,
                Status ?? string.Empty,
                SnappshopId ?? string.Empty,
                SnappshopProductCode ?? string.Empty,
                SnappshopName ?? string.Empty,
                SnappshopEditLink ?? string.Empty,
                SnappshopLink ?? string.Empty,
                SnappshopColor ?? string.Empty,
                SnappshopGuarantee ?? string.Empty
            };
        }
    }
}
