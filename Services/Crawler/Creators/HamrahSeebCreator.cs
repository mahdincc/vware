using Crawler.Core;
using Crawler.Interfaces;
using Crawler.Providers;

namespace Crawler.Creators
{
    public class HamrahSeebCreator : ShopCreator
    {
        public override IShopFactory FactoryMethod()
        {
            return new HamrahSeebProvider()
            {
                IsActive = this.IsActive,
                Options = this.Options
            };
        }
    }
}
