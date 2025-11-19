namespace Viravin.TapsiShop.Service.Options
{
    public class TapsiPricingOptions
    {
        public bool Enabled { get; set; } = true;

        public decimal CommissionPercent { get; set; } = 1.5m;

        public decimal MinProfitPercent { get; set; } = 5m;

        public decimal FixedCostRial { get; set; } = 1_000_000m;

        public decimal RoundingStepRial { get; set; } = 10m;

        public string TokenName { get; set; } = "5";

        public bool RequireSupplierPriceFromDb { get; set; } = false;
    }
}
