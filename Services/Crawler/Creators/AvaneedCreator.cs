using Crawler.Core;
using Crawler.Interfaces;
using Crawler.Providers;

namespace Crawler.Creators
{
    public class AvaneedCreator : ShopCreator
    {
        public override IShopFactory FactoryMethod()
        {
            return new AvaneedProvider()
            {
                IsActive = this.IsActive,
                Options = this.Options
            };
        }
    }
}
