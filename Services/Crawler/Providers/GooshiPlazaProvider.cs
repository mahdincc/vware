using Crawler.Base;
using Crawler.Helper;
using Crawler.Interfaces;
using Crawler.Models.Domains;
using Crawler.Models.Shops;
using Domains.Enums;
using Domains.Models.Crawler;
using Domains.ViewModels;
using GiliX.Common;
using HtmlAgilityPack;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using OpenQA.Selenium;


namespace Crawler.Providers
{
    public class GooshiPlazaProvider : BaseProvider, IShopFactory
    {
        #region Fields and Variables
        public string Name => "گوشی پلازا";

        public ConsoleColor Color => ConsoleColor.DarkGreen;

        public string BaseUrl => "https://gooshiplaza.com/";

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
                case CrawlerMethod.HtmlAgilityPack:
                    products = await GetDataHtmlAgilityPackAsync(url, options);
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
                ByMain = By.CssSelector("div[class*='Titles_titles']"),
                ByUnavailable = By.CssSelector("div[class*='BuyBox_unavailable-buy-box']"),
                ByError404 = By.CssSelector("button[class*='error-container_error']")
            };
            options = options ?? new CrawlerOptions();
            var driver = await InitializeCrawler(url, options, locators);
            if (driver == null)
            {
                return products;
            }

            try
            {
                throw new NotImplementedException();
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

        private async Task<List<ProductShopViewModel>> GetDataHtmlAgilityPackAsync(string url, CrawlerOptions options)
        {
            url = url.UrlCorrection();
            List<ProductShopViewModel> products = new List<ProductShopViewModel>();

            if (!url.Contains(BaseUrl))
            {
                url = BaseUrl + url;
            }


            int cnt = 0;
            bool find = false;

            while (cnt <= options.RepeatCount)
            {
                cnt++;
                var httpClient = new HttpClient();
                try
                {
                    var html = await httpClient.GetStringAsync(url);
                    var htmlDocument = new HtmlDocument();
                    htmlDocument.LoadHtml(html);

                    find = true;

                    var productInfoElement = htmlDocument.DocumentNode.SelectSingleNode("//form[contains(@class, 'variations_form cart')]");
                    string? productInfo = productInfoElement.GetAttributeValue("data-product_variations", string.Empty);
                    if (!productInfo.IsNullOrEmpty())
                    {
                        productInfo = productInfo.UrlCorrection().ToUtf8().Replace("&quot;", "\"");
                        List<GooshiPlazaModel> productItems = JsonConvert.DeserializeObject<List<GooshiPlazaModel>>(productInfo);

                        if (productItems != null && productItems.Count > 0)
                        {
                            bool isNotInStock = productItems.All(product => product.IsInStock == false);
                            if (!isNotInStock)
                            {
                                #region Color List
                                Dictionary<string, string> colorDictionary = new();
                                HtmlNodeCollection colorElements = htmlDocument.DocumentNode.SelectNodes("//select[@id='pa_color']/option");
                                foreach (var colorElement in colorElements)
                                {
                                    string enColor = colorElement.GetAttributeValue("value", string.Empty).Trim().UrlCorrection().ToUtf8();
                                    if (!enColor.IsNullOrEmpty())
                                    {
                                        if (!colorDictionary.ContainsKey(enColor))
                                        {
                                            string faColor = colorElement.InnerText.Trim().UrlCorrection().ToUtf8();
                                            colorDictionary.Add(enColor, faColor);
                                        }
                                    }
                                }
                                #endregion

                                var breadcrumbElements = htmlDocument.DocumentNode.SelectNodes("//nav[@class='wd-breadcrumbs woocommerce-breadcrumb']/span");

                                #region Title
                                string titleFa = breadcrumbElements.Last().InnerText.Replace("\n", "").Replace("\t", "").Trim();
                                string titleEn = htmlDocument.DocumentNode.SelectSingleNode("//span[@class='wd-attr-term']/p").InnerText.Trim();
                                Dictionary<string, string> titles = new()
                                {
                                    { "fa", titleFa },
                                    { "en", titleEn }
                                };
                                #endregion

                                #region Category
                                string category = breadcrumbElements.Skip(2).First().InnerText.Replace("\n", "").Replace("\t", "").Trim();
                                #endregion

                                #region Brand
                                string brand = "";
                                var brandElement = htmlDocument.DocumentNode.SelectSingleNode("//script[@type='application/ld+json']");
                                if (brandElement != null)
                                {
                                    var productDetails = brandElement.InnerText.Trim().UrlCorrection().ToUtf8();
                                    var root = JObject.Parse(productDetails);
                                    var paBrand = root.Descendants()
                                                      .OfType<JProperty>()
                                                      .FirstOrDefault(prop => prop.Name == "name" && prop.Value?.ToString() == "pa_brand");

                                    if (paBrand != null)
                                    {
                                        var parent = paBrand.Parent as JObject;
                                        if (parent != null && parent["value"] != null)
                                        {
                                            brand = parent["value"].ToString().ToLower().Replace("brand", "").Trim();
                                        }
                                    }
                                }
                                #endregion

                                var inStockProductList = productItems.Where(product => product.IsInStock).ToList();
                                foreach (var inStockProduct in inStockProductList)
                                {
                                    #region color
                                    string color = inStockProduct.Attributes.Color.Trim();
                                    if (!color.IsNullOrEmpty() && colorDictionary.Count > 0)
                                    {
                                        if (colorDictionary.ContainsKey(color))
                                        {
                                            color = colorDictionary[color];
                                        }
                                    }
                                    #endregion

                                    #region Warranty
                                    string warranty = inStockProduct.Attributes.Guarantee.Trim().Replace("-", " ");
                                    if (!inStockProduct.Attributes.Manufacturer.IsNullOrEmpty())
                                    {
                                        warranty += " | " + inStockProduct.Attributes.Manufacturer.Trim();
                                    }
                                    #endregion

                                    #region Price
                                    string productPriceUnit = "تومان";
                                    long productPrice = inStockProduct.DisplayRegularPrice;
                                    long productPriceWithDiscount = inStockProduct.DisplayPrice;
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
                catch (HttpRequestException ex)
                {
                    var msg = $"URL: {url} - Error: {ex.Message}";
                    if (!msg.Contains("404"))
                    {
                        if (ex.InnerException != null && !string.IsNullOrEmpty(ex.InnerException.Message))
                        {
                            msg += ", Inner: " + ex.InnerException.Message;
                        }
                        Serilog.Log.Error($"{GetThis()}: {msg}");
                    }

                    var words = new List<string> {
                        "too many requests",
                        "ssl connection",
                        "connection attempt failed"
                    };
                    //if (!msg.ToLower().Contains("ssl connection") && !msg.ToLower().Contains("too many requests") && !msg.ToLower().Contains("connection attempt failed"))
                    if (!words.Any(w => msg.ToLower().Contains(w)))
                    {
                        find = true;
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

                    var words = new List<string> {
                        "too many requests",
                        "ssl connection",
                        "connection attempt failed"
                    };
                    //if (!msg.ToLower().Contains("ssl connection") && !msg.ToLower().Contains("too many requests") && !msg.ToLower().Contains("connection attempt failed"))
                    if (!words.Any(w => msg.ToLower().Contains(w)))
                    {
                        find = true;
                    }
                }
                finally
                {
                    httpClient.Dispose();
                }

                if (find)
                {
                    break;
                }
                else
                {
                    await Task.Delay((int)(options.Delay * 1000));
                }
            }
            return products;
        }
        #endregion
    }
}
