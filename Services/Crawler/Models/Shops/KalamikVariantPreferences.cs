namespace Crawler.Models.Shops
{
    public sealed class KalamikVariantPreferences
    {
        public static KalamikVariantPreferences Empty { get; } = new();

        public string? DesiredColorTitle { get; init; }

        public int? DesiredWarrantyMonths { get; init; }

        public bool HasHints => !string.IsNullOrWhiteSpace(DesiredColorTitle) || DesiredWarrantyMonths.HasValue;
    }
}
