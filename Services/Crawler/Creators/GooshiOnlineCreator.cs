using Crawler.Core;
using Crawler.Interfaces;
using Crawler.Providers;

namespace Crawler.Creators
{
    public class GooshiOnlineCreator : ShopCreator
    {
        public override IShopFactory FactoryMethod()
        {
            return new GooshiOnlineProvider
            {
                IsActive = this.IsActive,
                Options = this.Options
            };
        }
    }
}
