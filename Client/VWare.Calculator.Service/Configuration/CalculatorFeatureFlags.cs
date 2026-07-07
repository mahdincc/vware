namespace VWare.Calculator.Service.Configuration
{
    public class CalculatorFeatureFlags
    {
        public const string SectionName = "FeatureFlags";

        /// <summary>
        /// When true, Calculator reads supplier prices from the new SupplierOffers table
        /// instead of the legacy SupplierOfferPrices table.
        /// Default: false (reads from legacy schema).
        /// </summary>
        public bool ReadFromNewSchema { get; set; } = false;
    }
}
