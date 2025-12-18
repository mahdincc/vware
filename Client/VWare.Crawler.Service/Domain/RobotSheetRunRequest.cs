using Domains.Enums;

namespace VWare.Crawler.Service.Domain
{
    public sealed class RobotSheetRunRequest
    {
        public Shop? ShopFilter { get; init; }

        public int? MaxRows { get; init; }

        public bool UseDb { get; init; } = true;

        public string? OutputPath { get; init; }

        public string? RunKey { get; init; }
    }
}
