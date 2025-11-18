namespace Viravin.TapsiShop.Service.Options
{
    public class TapsiIndependentPriceOptions
    {
        public bool Enabled { get; set; } = false;

        // Column index (0-based) in the Google Sheet that contains the base price for Tapsi in RIAL.
        public int? BasePriceColumnIndex { get; set; }

        // Percentages, e.g. 30 means 30%.
        public decimal DefaultMarginPercent { get; set; } = 30m;
        public decimal CommissionPercent { get; set; } = 0m;

        // Absolute shipping/handling cost in RIAL.
        public decimal ShippingCostRial { get; set; } = 0m;

        // Rounding step in RIAL (e.g. 10,000 means round up to the nearest 10,000 RIAL).
        public decimal RoundingStepRial { get; set; } = 10000m;
    }
}
