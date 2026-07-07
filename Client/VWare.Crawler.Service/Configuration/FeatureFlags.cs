namespace VWare.Crawler.Service.Configuration
{
    public class FeatureFlags
    {
        public const string SectionName = "FeatureFlags";

        public bool EnableNewSchemaPersistence { get; set; } = false;
    }
}
