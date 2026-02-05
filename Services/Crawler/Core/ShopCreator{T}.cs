using Crawler.Base;
using Crawler.Interfaces;

namespace Crawler.Core
{
    public class ShopCreator<TProvider> : ShopCreator
        where TProvider : BaseProvider, IShopFactory, new()
    {
        public override IShopFactory FactoryMethod()
        {
            return new TProvider
            {
                IsActive = IsActive,
                Options = Options
            };
        }
    }
}
