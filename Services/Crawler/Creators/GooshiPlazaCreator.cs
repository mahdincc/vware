using Crawler.Core;
using Crawler.Interfaces;
using Crawler.Providers;

namespace Crawler.Creators
{
    public class GooshiPlazaCreator : ShopCreator
    {
        public override IShopFactory FactoryMethod()
        {
            return new GooshiPlazaProvider()
            {
                IsActive = this.IsActive,
                Options = this.Options
            };
        }
    }
}
