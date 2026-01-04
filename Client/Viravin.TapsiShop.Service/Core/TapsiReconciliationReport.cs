namespace Viravin.TapsiShop.Service.Core
{
    public sealed class TapsiReconciliationReport
    {
        public int CheckedSkuCount { get; set; }
        public int MatchCount { get; set; }
        public int MismatchCount { get; set; }
        public int MissingDbPriceCount { get; set; }
        public int MissingTapsiProductCount { get; set; }
        public int SkippedCount { get; set; }
        public List<TapsiDriftEntry> TopDiffs { get; set; } = new();
    }

    public sealed class TapsiDriftEntry
    {
        public string Sku { get; set; } = string.Empty;
        public decimal ExpectedOriginalPriceRial { get; set; }
        public decimal ExpectedFinalPriceRial { get; set; }
        public int ExpectedStock { get; set; }
        public decimal ActualOriginalPriceRial { get; set; }
        public decimal ActualFinalPriceRial { get; set; }
        public int ActualStock { get; set; }
        public decimal OriginalPriceDiffRial { get; set; }
        public decimal FinalPriceDiffRial { get; set; }
        public int StockDiff { get; set; }
    }
}
