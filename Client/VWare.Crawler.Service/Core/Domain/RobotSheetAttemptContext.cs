using VWare.Crawler.Service.Execution;
using VWare.Crawler.Service.Shops;
using VWare.Crawler.Service.Sources;

namespace VWare.Crawler.Service.Domain
{
    public sealed record RobotSheetAttemptContext(
        RobotDataModelRow Row,
        SupplierColumnDefinition Supplier,
        ShopMapping Mapping,
        string OriginalLink,
        string NormalizedLink,
        string RequestedColor,
        bool SupplierColorProvided,
        string SupplierColorRaw,
        string SnappColor,
        string? SupplierPartNumber,
        WarrantyResolution Warranty,
        bool ShouldCrawl)
    {
        public bool IsDuplicate { get; init; }
        public int? CanonicalAttemptIndex { get; init; }
    }
}
