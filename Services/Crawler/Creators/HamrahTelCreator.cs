using Crawler.Core;
using Crawler.Interfaces;
using Crawler.Providers;

namespace Crawler.Creators
{
    public class HamrahTelCreator : ShopCreator
    {
        public override IShopFactory FactoryMethod()
        {
            return new HamrahTelProvider
            {
                IsActive = this.IsActive,
                Options = this.Options
            };
        }
    }
}
