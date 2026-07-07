using Crawler.Core;
using Domains.Enums;
using Domains.Models.Crawler;

namespace VWare.Crawler.Service.Domain
{
    public sealed class ShopRuntimeProfile
    {
        public required Shop Shop { get; init; }

        public required CrawlerOptions Options { get; init; }

        public required CrawlerMethod Method { get; init; }

        public required bool IsActive { get; init; }

        public required ShopCreator Creator { get; init; }
    }
}
