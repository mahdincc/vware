using Crawler.Core;
using Crawler.Interfaces;
using Crawler.Providers;

namespace Crawler.Creators
{
    public class TellStarCreator : ShopCreator
    {
        public override IShopFactory FactoryMethod()
        {
            return new TellStarProvider
            {
                IsActive = this.IsActive,
                Options = this.Options
            };
        }
    }
}
