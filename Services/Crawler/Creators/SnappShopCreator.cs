using Crawler.Core;
using Crawler.Interfaces;
using Crawler.Provider;

namespace Crawler.Creators
{
    public class SnappShopCreator : ShopCreator
    {
        public override IShopFactory FactoryMethod()
        {
            return new SnappShopProvider()
            {
                IsActive = this.IsActive,
                Options = this.Options
            };
        }
    }
}
