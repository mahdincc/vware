namespace Viravin.TapsiShop.Service.Options
{
    public class TapsiPricingOptions
    {
        public bool Enabled { get; set; } = true;

        /// <summary>Main profit target (%) applied to supplier cost.</summary>
        public decimal ProfitPercent { get; set; } = 20m;

        /// <summary>Marketplace commission (%) applied after profit/fixed cost.</summary>
        public decimal CommissionPercent { get; set; } = 1.5m;

        /// <summary>Minimum acceptable profit percent versus supplier cost.</summary>
        public decimal MinProfitPercent { get; set; } = 5m;

        /// <summary>Fixed overhead (rial) added on top of percentage profit.</summary>
        public decimal FixedCostRial { get; set; } = 100_000m;

        /// <summary>Rounding step (rial) for final price.</summary>
        public decimal RoundingStepRial { get; set; } = 10_000m;

        /// <summary>Name used when refreshing Tapsi tokens.</summary>
        public string TokenName { get; set; } = "VWare";

        public bool RequireSupplierPriceFromDb { get; set; } = false;
    }
}
