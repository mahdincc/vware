using System.Collections.Generic;
using System.Linq;
using Domains.Enums;

namespace VWare.Crawler.Service.Shops
{
    public static class ShopMethodSupport
    {
        private static readonly IReadOnlyDictionary<Shop, HashSet<CrawlerMethod>> SupportedMethods =
            new Dictionary<Shop, HashSet<CrawlerMethod>>
            {
                { Shop.SnappShop, new HashSet<CrawlerMethod> { CrawlerMethod.Api } },
                { Shop.Digikala, new HashSet<CrawlerMethod> { CrawlerMethod.Api } },
                { Shop.HamrahTel, new HashSet<CrawlerMethod> { CrawlerMethod.Api } },
                { Shop.Mobile140, new HashSet<CrawlerMethod> { CrawlerMethod.Api, CrawlerMethod.Selenium } },
                { Shop.Lipak, new HashSet<CrawlerMethod> { CrawlerMethod.HtmlAgilityPack } },
                { Shop.GooshiShop, new HashSet<CrawlerMethod> { CrawlerMethod.HtmlAgilityPack, CrawlerMethod.Selenium } },
                { Shop.TechnoLife, new HashSet<CrawlerMethod> { CrawlerMethod.HtmlAgilityPack, CrawlerMethod.Selenium } },
                { Shop.Farnaa, new HashSet<CrawlerMethod> { CrawlerMethod.HtmlAgilityPack, CrawlerMethod.Selenium } },
                { Shop.Avaneed, new HashSet<CrawlerMethod> { CrawlerMethod.HtmlAgilityPack, CrawlerMethod.Selenium } },
                { Shop.Barsam, new HashSet<CrawlerMethod> { CrawlerMethod.HtmlAgilityPack, CrawlerMethod.Selenium } },
                { Shop.Ctelecom, new HashSet<CrawlerMethod> { CrawlerMethod.HtmlAgilityPack, CrawlerMethod.Selenium } },
                { Shop.GooshiOnline, new HashSet<CrawlerMethod> { CrawlerMethod.HtmlAgilityPack, CrawlerMethod.Selenium } },
                { Shop.GooshiPlaza, new HashSet<CrawlerMethod> { CrawlerMethod.HtmlAgilityPack, CrawlerMethod.Selenium } },
                { Shop.TellStar, new HashSet<CrawlerMethod> { CrawlerMethod.HtmlAgilityPack, CrawlerMethod.Selenium } },
                { Shop.HamrahSeeb, new HashSet<CrawlerMethod> { CrawlerMethod.HtmlAgilityPack, CrawlerMethod.Selenium } },
                { Shop.PershiaMobile, new HashSet<CrawlerMethod> { CrawlerMethod.HtmlAgilityPack, CrawlerMethod.Selenium } },
                { Shop.SanaHamrah, new HashSet<CrawlerMethod> { CrawlerMethod.HtmlAgilityPack, CrawlerMethod.Selenium } },
                { Shop.Kalamik, new HashSet<CrawlerMethod> { CrawlerMethod.HtmlAgilityPack, CrawlerMethod.Selenium } },
                { Shop.Zitro, new HashSet<CrawlerMethod> { CrawlerMethod.HtmlAgilityPack } },
                { Shop.Moboniaz, new HashSet<CrawlerMethod> { CrawlerMethod.HtmlAgilityPack } }
            };

        public static bool IsSupported(Shop shop, CrawlerMethod method)
        {
            return SupportedMethods.TryGetValue(shop, out var methods) && methods.Contains(method);
        }

        public static IReadOnlyCollection<CrawlerMethod> GetSupportedMethods(Shop shop)
        {
            return SupportedMethods.TryGetValue(shop, out var methods)
                ? methods
                : new HashSet<CrawlerMethod>();
        }

        public static IReadOnlyCollection<Shop> KnownShops => SupportedMethods.Keys.ToList();
    }
}
