//using System.ComponentModel;

//namespace Amin
//{
//    public enum Shop : int
//    {
//        SnappShop = 0,
//        Mobile140 = 1,
//        GooshiShop = 2
//    }

//    public enum CrawlerMethod : int
//    {
//        Selenium = 0,
//        Api = 1,
//        HtmlAgilityPack = 2,
//    }

//    public class CrawlerOptions
//    {
//        public CrawlerOptions()
//        {
//            ShowChrome = false;
//            Method = CrawlerMethod.Selenium;
//        }
//        [DefaultValue(false)]
//        public bool ShowChrome { get; set; }
//        [DefaultValue(CrawlerMethod.Selenium)]
//        public CrawlerMethod Method { get; set; }
//    }

//    public class ProductShopViewModel
//    {
//        public string Link { get; set; }
//        public string Name { get; set; }
//        public string Category { get; set; }
//        public string? Warranty { get; set; }
//        public string Seller { get; set; }
//        public string DeliveryType { get; set; }
//        public string Color { get; set; }
//        public Int64 Price { get; set; }
//        public int PriceDiscountPercent { get; set; }
//        public string? PriceUnit { get; set; }
//        [DefaultValue(false)]
//        public bool IsInBox { get; set; }
//    }

//    public interface IShopFactory
//    {
//        public string Name { get; }
//        public bool IsActive { get; set; }
//        public CrawlerOptions Options { get; set; }
//        public Task<List<ProductShopViewModel>> GetDataAsync(string url);
//    }

//    public abstract class ShopCreator : IShopFactory
//    {
//        public abstract IShopFactory FactoryMethod();
//        public string Name => FactoryMethod().Name;
//        public bool IsActive { get; set; }
//        public CrawlerOptions Options { get; set; }
//        public virtual async Task<List<ProductShopViewModel>> GetDataAsync(string url)
//        {
//            return await FactoryMethod().GetDataAsync(url);
//        }
//    }

//    public class SnappShopCreator : ShopCreator
//    {
//        public override IShopFactory FactoryMethod()
//        {
//            return new SnappShopProvider();
//        }
//    }

//    public class SnappShopProvider : IShopFactory
//    {
//        public string Name => "اسنپ شاپ";

//        public bool IsActive { get; set; }

//        public CrawlerOptions Options { get; set; }

//        public async Task<List<ProductShopViewModel>> GetDataAsync(string url)
//        {
//            List<ProductShopViewModel> products = new List<ProductShopViewModel>();
//            var options = Options ?? new CrawlerOptions();
//            switch (options.Method)
//            {
//                case CrawlerMethod.Selenium:
//                    products = await GetDataSeleniumAsync(url, options);
//                    break;
//            }
//            return products;
//        }

//        public async Task<List<ProductShopViewModel>> GetDataSeleniumAsync(string url, CrawlerOptions options)
//        {
//            return new List<ProductShopViewModel>();
//        }
//    }

//    public abstract class BaseClass
//    {
//        public string GetThis([System.Runtime.CompilerServices.CallerMemberName] string memberName = "")
//        {
//            return this.GetType().FullName + "." + memberName + "()";
//        }

//        public Dictionary<Shop, (int index, ShopCreator shopCreator)> ShopMappings()
//        {
//            return new Dictionary<Shop, (int Index, ShopCreator shopCreator)>
//            {
//                { Shop.SnappShop, (1, shopCreator: new SnappShopCreator() { IsActive = true, Options = new CrawlerOptions{ Method = CrawlerMethod.Selenium } })  },
//            };

//        }
//    }
//    public class Program: BaseClass
//    {
//        public async Task Main(string[] args)
//        {
//            string link = "hhttp://amin.com/product123";
//            foreach (var shop in Enum.GetValues<Shop>())
//            {
//                if (ShopMappings().TryGetValue(shop, out var mapping))
//                {
//                    ShopCreator? shopCreator = mapping.shopCreator;
//                    if (shopCreator != null && shopCreator.IsActive)
//                    {
//                        List<ProductShopViewModel> productList = await shopCreator.GetDataAsync(link);
//                    }
//                }
//            }
//        }
//    }
//}