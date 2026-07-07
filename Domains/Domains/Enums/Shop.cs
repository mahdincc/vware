namespace Domains.Enums
{
    public enum Shop : int
    {
        SnappShop = 0,
        Mobile140 = 1,
        GooshiShop = 2,
        Lipak = 3,
        TechnoLife = 4,
        HamrahTel = 5,
        Farnaa = 6,
        Avaneed = 7,
        Barsam = 8,
        Ctelecom = 9,
        GooshiOnline = 10,
        Digikala = 11,
        GooshiPlaza = 12,
        TellStar = 13,
        HamrahSeeb = 14,
        PershiaMobile = 15,
        SanaHamrah = 16,
        Kalamik = 17,
        Zitro = 18,
        OfflinePurchased = 19,
        OfflineInput1 = 20,
        OfflineInput2 = 21,
        TapsiShop = 22,
        NineteenKala = 23,
        Kalatik = 24,
        Moboniaz = 25,
    }

    public enum Delivery : int
    {
        SnappShop_Express = 0,
        SnappShop_Normal = 1,
        SnappShop_Express_Normal = 2,
        Mobile140_Express = 3,
        GooshiShop_Express = 4,
        Lipak_Express = 5,
        Lipak_Normal = 6,
        Lipak_InPerson = 7,
        TechnoLife_Express = 8,
        TechnoLife_Normal = 9,
        TechnoLife_InPerson = 10,
        HamrahTel_Express = 11,
        HamrahTel_InPerson = 12,
    }

    public enum PriceBalanceType : int
    {
        Minus = 0,
        Sum = 1
    }

    public enum CrawlerMethod : int 
    {
        Selenium = 0,
        Api = 1,
        HtmlAgilityPack = 2,
    }

    public static class StringExtensions
    {
        public static T ToEnum<T>(this string value)
        {
            return (T)Enum.Parse(typeof(T), value, true);
        }
    }
}
