using Crawler.Core;
using Crawler.Interfaces;
using Crawler.Providers;

namespace Crawler.Creators
{
    public class BarsamCreator : ShopCreator
    {
        public override IShopFactory FactoryMethod()
        {
            return new BarsamProvider
            {
                IsActive = this.IsActive,
                Options = this.Options
            };
        }
    }
}
