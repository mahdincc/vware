using System;
using Crawler.Interfaces;
using Crawler.Provider;
using Crawler.Providers;
using Domains.Enums;
using VWare.Crawler.Service.Configuration;

namespace VWare.Crawler.Service.Providers
{
    public static class ShopProviderFactory
    {
        public static IShopFactory? Create(Shop shop, ShopCrawlProfile profile)
        {
            IShopFactory? provider = shop switch
            {
                Shop.Kalamik => new KalamikProvider(),
                Shop.SnappShop => new SnappShopProvider(),
                Shop.GooshiOnline => new GooshiOnlineProvider(),
                Shop.GooshiShop => new GooshiShopProvider(),
                Shop.GooshiPlaza => new GooshiPlazaProvider(),
                Shop.Mobile140 => new Mobile140Provider(),
                Shop.TechnoLife => new TechnoLifeProvider(),
                Shop.HamrahTel => new HamrahTelProvider(),
                Shop.Farnaa => new FarnaaProvider(),
                Shop.Avaneed => new AvaneedProvider(),
                Shop.Barsam => new BarsamProvider(),
                Shop.Ctelecom => new CtelecomProvider(),
                Shop.Digikala => new DigikalaProvider(),
                Shop.TellStar => new TellStarProvider(),
                Shop.HamrahSeeb => new HamrahSeebProvider(),
                Shop.PershiaMobile => new PershiaMobileProvider(),
                Shop.SanaHamrah => new SanaHamrahProvider(),
                Shop.Zitro => new ZitroProvider(),
                _ => null
            };

            if (provider != null)
            {
                provider.IsActive = true;
                provider.Options = profile.ToCrawlerOptions();
            }

            return provider;
        }
    }
}
