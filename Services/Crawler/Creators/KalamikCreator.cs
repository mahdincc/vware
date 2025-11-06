using Crawler.Core;
using Crawler.Interfaces;
using Crawler.Providers;

namespace Crawler.Creators
{
    public class KalamikCreator : ShopCreator
    {
        public override IShopFactory FactoryMethod()
        {
            return new KalamikProvider()
            {
                IsActive = this.IsActive,
                Options = this.Options
            };
        }
    }
}
