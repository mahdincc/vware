using Crawler.Base;
using Crawler.Helper;
using Crawler.Interfaces;
using Crawler.Models.Domains;
using Crawler.Models.Shops;
using Domains.Enums;
using Domains.Models.Crawler;
using Domains.ViewModels;
using GiliX.Common;
using Newtonsoft.Json;
using OpenQA.Selenium;
using System.Net;
using System.Security.Authentication;

namespace Crawler.Providers
{
    public class HamrahTelProvider : BaseProvider, IShopFactory
    {
        #region Fields and Variables
        public string Name => "همراه‌تل";

        public ConsoleColor Color => ConsoleColor.DarkGreen;

        public string BaseUrl => "https://hamrahtel.com/";

        public bool IsActive { get; set; }

        public CrawlerOptions? Options { get; set; }

        public string? Username => null;

        public string? Password => null;
        #endregion

        #region Main Methods
        public async Task<List<ProductShopViewModel>> GetDataAsync(string url)
        {
            List<ProductShopViewModel> products = new List<ProductShopViewModel>();
            var options = Options ?? new CrawlerOptions();
            switch (options.Method)
            {
                case CrawlerMethod.Selenium:
                    products = await GetDataSeleniumAsync(url, options);
                    break;
                case CrawlerMethod.Api:
                    products = await GetDataApiAsync(url, options);
                    break;
            }
            return products;
        }
        #endregion

        #region Methods
        private async Task<List<ProductShopViewModel>> GetDataSeleniumAsync(string url, CrawlerOptions options)
        {
            url = url.UrlCorrection();
            List<ProductShopViewModel> products = new List<ProductShopViewModel>();

            if (!url.Contains(BaseUrl))
            {
                url = BaseUrl + url;
            }

            CrawlerLocators locators = new CrawlerLocators
            {
                ByMain = By.XPath("//div[@class='lg:w-full lg:max-w-320 lg:px-2 xl:px-0 lg:mx-auto hidden lg:block']//p"),
                ByUnavailable = By.XPath("//div[@class='text-center w-full' and text()='ناموجود']"),
                ByError404 = By.XPath("//img[contains(@src, '404-badge')]")
            };
            var driver = await InitializeCrawler(url, options, locators);
            if (driver == null)
            {
                return products;
            }
            try
            {
                #region Title
                var elementTitle = driver.FindElement(By.XPath("//h1[@class='text-md font-semibold mr-2']"));
                string title = elementTitle.Text.Trim();
                #endregion

                #region Category
                var elementCategory = driver.FindElement(By.XPath("//div[@class='lg:w-full lg:max-w-320 lg:px-2 xl:px-0 lg:mx-auto hidden lg:block']//p"));
                string category = elementCategory.Text.Replace("/", "").Trim();
                #endregion

                #region Warranty
                //string warranty = "گارانتی 18ماهه شرکتی";
                string warranty = "";
                var subText = "با گارانتی";
                if (title.Contains(subText))
                {
                    int startIndex = title.IndexOf(subText, StringComparison.Ordinal);
                    warranty = title.Substring(startIndex).Replace("با", "").Trim();
                }
                #endregion

                //

                IReadOnlyCollection<IWebElement> elementsColor = driver.FindElements(By.XPath("//div[@class='flex justify-between items-center mb-3 w-full']"));
                foreach (IWebElement elementcolor in elementsColor)
                {
                    var infoElementList = elementcolor.Text.Split(new string[] { Environment.NewLine }, StringSplitOptions.None);
                    string color = infoElementList[0].Trim();
                    subText = "گارانتی";
                    if (color.Contains(subText))
                    {
                        var colorInfo = color.Split('-');
                        color = colorInfo[0].Trim();
                        warranty = colorInfo[1].Trim();
                    }
                    if (warranty.IsNullOrEmpty() && category.Contains("موبایل"))
                    {
                        warranty = "گارانتی 18ماهه شرکتی";
                    }

                    string productPriceUnit = "تومان";
                    long productPrice = 0;
                    int productPriceDiscountPercent = 0;
                    long productPriceWithDiscount = 0;

                    productPrice = long.Parse(infoElementList[1].Replace(productPriceUnit, "").Replace("٬", "").Trim().PersianToEnglish());

                    if (infoElementList.Length == 4)
                    {
                        productPriceWithDiscount = long.Parse(infoElementList[2].Replace(productPriceUnit, "").Replace("٬", "").Trim().PersianToEnglish());
                        productPriceDiscountPercent = ToolsHelper.GetPercentage(productPrice, productPriceWithDiscount);
                    }

                    ProductShopViewModel product = new ProductShopViewModel()
                    {
                        Name = title,
                        EnName = title,
                        Category = category,
                        Color = color,
                        Seller = this.Name,
                        DeliveryType = "اکسپرس",
                        Warranty = warranty,
                        Price = productPrice,
                        PriceWithDiscount = productPriceWithDiscount,
                        PriceDiscountPercent = productPriceDiscountPercent,
                        PriceUnit = productPriceUnit,
                        Link = url,
                        IsInBox = true
                    };
                    products.Add(product);
                }
            }
            catch (Exception ex)
            {
                var msg = $"URL: {url} - Error: {ex.Message}";
                if (ex.InnerException != null && !string.IsNullOrEmpty(ex.InnerException.Message))
                {
                    msg += ", Inner: " + ex.InnerException.Message;
                }
                Serilog.Log.Error($"{GetThis()}: {msg}");
            }
            finally
            {
                driver.Quit();
            }

            return products;
        }

        private async Task<List<ProductShopViewModel>> GetDataApiAsync(string url, CrawlerOptions options)
        {
            List<ProductShopViewModel> products = new List<ProductShopViewModel>();

            url = url.UrlCorrection();

            var handler = new HttpClientHandler()
            {
                AllowAutoRedirect = true,
                UseCookies = true,
                CookieContainer = new CookieContainer(),
                SslProtocols = SslProtocols.Tls13 // Enforcing TLS 1.3
            };

            using HttpClient client = new HttpClient(handler);

            try
            {
                List<string> urlInfo = url.Split("/").ToList();
                string? productSlug = urlInfo.LastOrDefault();
                if (!productSlug.IsNullOrEmpty())
                {
                    string slug = productSlug.Trim();
                    var request = new HttpRequestMessage(HttpMethod.Post, "https://core-api.hamrahtel.com/graphql/");
                    var content = new StringContent("{ \"operationName\": \"ProductDetail\", \"variables\": { \"channel\": \"customer\", \"slug\": \"" + slug + "\" }, \"query\": \"query ProductDetail($slug: String!, $channel: String = \\\"customer\\\") { publicProduct(slug: $slug, channel: $channel) { id name isAvailable slug seoDescription description isAvailableForPurchase attributes { attribute { id name slug type __typename } values { id name value file {  url  __typename } __typename } __typename } variants { id name quantityAvailable isOfoghSubjected quantityLimitPerCustomer quantityLimitPerCustomerPerDay metafields(keys: [\\\"order\\\"]) attributes { attribute {  name  slug  __typename } values {  name  value  file { url __typename  }  __typename } __typename } pricing { ...ProductPricingFragment __typename } __typename } category { name id slug parent { name id slug __typename } __typename } media { id alt uri { url __typename } __typename } __typename }}fragment ProductPricingFragment on VariantPricingInfo { discount { gross { amount __typename } __typename } price { gross { amount __typename } __typename } priceUndiscounted { gross { amount __typename } __typename } __typename}\"}", null, "application/json");
                    request.Content = content;
                    var response = await client.SendAsync(request);
                    response.EnsureSuccessStatusCode();
                    var responseBody = await response.Content.ReadAsStringAsync();
                    if (responseBody != null)
                    {
                        var model = JsonConvert.DeserializeObject<HamrahTelModel>(responseBody);
                        if (model != null)
                        {
                            var productItem = model.Data.PublicProduct;
                            if (productItem != null && productItem.IsAvailable)
                            {
                                var variants = productItem.Variants.Where(q => q.QuantityAvailable > 0 && q.Pricing != null).ToList();
                                if (variants != null && variants.Any())
                                {
                                    #region Title
                                    string titleFa = productItem.Name.Trim();
                                    Dictionary<string, string> titles = new()
                                    {
                                        { "fa", titleFa },
                                        { "en", titleFa }
                                    };
                                    #endregion

                                    #region Category
                                    string category = productItem.Category.Name.Trim();
                                    #endregion

                                    #region Brand
                                    string brand = "";
                                    var attributeElemnt = productItem.Attributes.FirstOrDefault(q => q.Attribute.Slug == "brand");
                                    if (attributeElemnt != null)
                                    {
                                        var brandElemnt = attributeElemnt.Values.FirstOrDefault();
                                        if (brandElemnt != null) 
                                        {
                                            brand = brandElemnt.Name.Trim();
                                        }
                                    }
                                    #endregion

                                    #region Warranty
                                    string warranty = "";
                                    string keyword = "با گارانتی";
                                    int startIndex = titleFa.IndexOf(keyword);
                                    if (startIndex != -1)
                                    {
                                        warranty = titleFa.Substring(startIndex).Replace("با ", "").Trim();
                                    }
                                    #endregion

                                    foreach (var variant in variants)
                                    {
                                        #region color
                                        string color = variant.Color.Trim();
                                        #endregion

                                        #region Price
                                        string productPriceUnit = "تومان";
                                        long productPrice = variant.Pricing.PriceUndiscounted.Gross.Amount;
                                        long productPriceWithDiscount = variant.Pricing.Price.Gross.Amount;
                                        int productPriceDiscountPercent = ToolsHelper.GetPercentage(productPrice, productPriceWithDiscount);
                                        #endregion

                                        ProductShopViewModel product = new ProductShopViewModel()
                                        {
                                            Name = titles["fa"],
                                            EnName = titles["en"],
                                            Category = category,
                                            Brand = brand,
                                            Color = color,
                                            Seller = this.Name,
                                            DeliveryType = "اکسپرس",
                                            Warranty = warranty,
                                            Price = productPrice,
                                            PriceWithDiscount = productPriceWithDiscount,
                                            PriceDiscountPercent = productPriceDiscountPercent,
                                            PriceUnit = productPriceUnit,
                                            Link = url,
                                            IsInBox = true
                                        };
                                        products.Add(product);
                                    }
                                }
                            }
                        }
                    }
                }
            }
            catch (HttpRequestException ex)
            {
                var msg = $"URL: {url} - Error: {ex.Message}";
                //if (!msg.Contains("404"))
                {
                    if (ex.InnerException != null && !string.IsNullOrEmpty(ex.InnerException.Message))
                    {
                        msg += ", Inner: " + ex.InnerException.Message;
                    }
                    Serilog.Log.Error($"{GetThis()}: {msg}");
                }
            }
            catch (Exception ex)
            {
                var msg = $"URL: {url} - Error: {ex.Message}";
                if (ex.InnerException != null && !string.IsNullOrEmpty(ex.InnerException.Message))
                {
                    msg += ", Inner: " + ex.InnerException.Message;
                }
                Serilog.Log.Error($"{GetThis()}: {msg}");
            }
            finally
            {
                client.Dispose();
            }

            return products;
        }
        #endregion

    }
}
