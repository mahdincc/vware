using Crawler.Core;
using Crawler.Interfaces;
using Crawler.Providers;

namespace Crawler.Creators
{
    public class Mobile140Creator : ShopCreator
    {
        public override IShopFactory FactoryMethod()
        {
            return new Mobile140Provider
            {
                IsActive = this.IsActive,
                Options = this.Options
            };
        }
    }
}
