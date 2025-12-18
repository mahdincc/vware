using System.Collections.Generic;
using System.Linq;
using Domains.Enums;
using VWare.Crawler.Service.Interfaces;

namespace VWare.Crawler.Service.Orchestration
{
    public sealed class ShopParserRegistry
    {
        private readonly Dictionary<Shop, IShopPageParser> _parsers;

        public ShopParserRegistry(IEnumerable<IShopPageParser> parsers)
        {
            _parsers = parsers.ToDictionary(p => p.Shop, p => p);
        }

        public IPageParser? Resolve(Shop shop)
        {
            return _parsers.TryGetValue(shop, out var parser) ? parser : null;
        }
    }
}
