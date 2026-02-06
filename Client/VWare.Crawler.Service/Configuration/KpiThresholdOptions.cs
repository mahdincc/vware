namespace VWare.Crawler.Service.Configuration
{
    public sealed class KpiThresholdOptions
    {
        public const string SectionName = "KpiThresholds";

        public decimal MinMatchRate { get; set; } = 0.95m;

        public decimal MaxErrorRate { get; set; } = 0.01m;

        public decimal MinPersistenceRate { get; set; } = 0.99m;

        public decimal MinQaAccuracy { get; set; } = 0.99m;
    }
}
