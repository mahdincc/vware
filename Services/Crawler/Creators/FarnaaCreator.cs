using Crawler.Core;
using Crawler.Interfaces;
using Crawler.Providers;

namespace Crawler.Creators
{
    public class FarnaaCreator : ShopCreator
    {
        public override IShopFactory FactoryMethod()
        {
            return new FarnaaProvider
            {
                IsActive = this.IsActive,
                Options = this.Options
            };
        }
    }
}
