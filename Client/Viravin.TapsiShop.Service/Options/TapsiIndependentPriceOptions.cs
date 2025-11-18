namespace Viravin.TapsiShop.Service.Options
{
    public class TapsiIndependentPriceOptions
    {
        public bool Enabled { get; set; } = false;

        public int? BasePriceColumnIndex { get; set; }

        public decimal DefaultMarginPercent { get; set; } = 30m;
        public decimal CommissionPercent { get; set; } = 0m;
        public decimal ShippingCostRial { get; set; } = 0m;
        public decimal RoundingStepRial { get; set; } = 1000m;
    }
}
