using Crawler.Core;
using Crawler.Interfaces;
using Crawler.Providers;

namespace Crawler.Creators
{
    public class TechnoLifeCreator : ShopCreator
    {
        public override IShopFactory FactoryMethod()
        {
            return new TechnoLifeProvider
            {
                IsActive = this.IsActive,
                Options = this.Options
            };
        }
    }
}
