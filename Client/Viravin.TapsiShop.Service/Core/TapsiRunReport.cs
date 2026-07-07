namespace Viravin.TapsiShop.Service.Core
{
    public sealed class TapsiRunReport
    {
        public string RunId { get; set; } = string.Empty;
        public string Mode { get; set; } = string.Empty;
        public DateTimeOffset StartedAt { get; set; }
        public DateTimeOffset FinishedAt { get; set; }
        public List<TapsiUpdateReportRow> Rows { get; set; } = new();
    }

    public sealed class TapsiUpdateReportRow
    {
        public string Sku { get; set; } = string.Empty;
        public string? ReferenceCode { get; set; }
        public long TargetOriginalPriceRial { get; set; }
        public long TargetFinalPriceRial { get; set; }
        public int TargetStock { get; set; }
        public string Outcome { get; set; } = string.Empty;
        public string? Reason { get; set; }
        public decimal? CurrentOriginalPriceRial { get; set; }
        public decimal? CurrentFinalPriceRial { get; set; }
        public int? CurrentStock { get; set; }
    }
}
