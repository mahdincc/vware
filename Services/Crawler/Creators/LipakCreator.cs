using Crawler.Core;
using Crawler.Interfaces;
using Crawler.Providers;

namespace Crawler.Creators
{
    public class LipakCreator : ShopCreator
    {
        public override IShopFactory FactoryMethod()
        {
            return new LipakProvider
            {
                IsActive = this.IsActive,
                Options = this.Options
            };
        }
    }
}
