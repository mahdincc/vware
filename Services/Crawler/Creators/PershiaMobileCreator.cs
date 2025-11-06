using Crawler.Core;
using Crawler.Interfaces;
using Crawler.Providers;

namespace Crawler.Creators
{
    public class PershiaMobileCreator : ShopCreator
    {
        public override IShopFactory FactoryMethod()
        {
            return new PershiaMobileProvider()
            {
                IsActive = this.IsActive,
                Options = this.Options
            };
        }
    }
}
