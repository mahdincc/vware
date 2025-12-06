using Crawler.Core;
using Crawler.Interfaces;
using Crawler.Providers;
using Domains.Models.Crawler;

namespace Crawler.Creators
{
    public class ZitroCreator : ShopCreator
    {
        public ZitroCreator()
        {
        }

        public ZitroCreator(bool isActive, CrawlerOptions options)
        {
            IsActive = isActive;
            Options = options;
        }

        public override IShopFactory FactoryMethod()
        {
            return new ZitroProvider(IsActive, Options ?? new CrawlerOptions());
        }
    }
}
