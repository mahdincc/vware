using Crawler.Core;
using Crawler.Interfaces;
using Crawler.Providers;

namespace Crawler.Creators
{
    public class SanaHamrahCreator : ShopCreator
    {
        public override IShopFactory FactoryMethod()
        {
            return new SanaHamrahProvider()
            {
                IsActive = this.IsActive,
                Options = this.Options
            };
        }
    }
}
