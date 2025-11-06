using Crawler.Core;
using Crawler.Interfaces;
using Crawler.Providers;

namespace Crawler.Creators
{
    public class GooshiShopCreator : ShopCreator
    {
        public override IShopFactory FactoryMethod()
        {
            return new GooshiShopProvider
            {
                IsActive = this.IsActive,
                Options = this.Options
            };
        }
    }
}
