using Crawler.Core;
using Crawler.Interfaces;
using Crawler.Providers;

namespace Crawler.Creators
{
    public class CtelecomCreator : ShopCreator
    {
        public override IShopFactory FactoryMethod()
        {
            return new CtelecomProvider
            {
                IsActive = this.IsActive,
                Options = this.Options
            };
        }
    }
}
