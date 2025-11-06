using Crawler.Base;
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
using System.Text.RegularExpressions;

namespace Crawler.Providers
{
    public class PershiaMobileProvider : BaseProvider, IShopFactory
    {
        #region Fields and Variables
        public string Name => "پرشیا موبایل";

        public ConsoleColor Color => ConsoleColor.DarkBlue;

        public string BaseUrl => "https://pershiamobile.com/";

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
                ByMain = By.CssSelector(""),
                ByUnavailable = By.CssSelector(""),
                ByError404 = By.CssSelector("")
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

                HttpClient httpClient = new HttpClient();
                try
                {
                    var html = await httpClient.GetStringAsync(url);
                    var htmlDocument = new HtmlDocument();
                    htmlDocument.LoadHtml(html);

                    find = true;

                    var scriptNode = htmlDocument.DocumentNode.SelectSingleNode("//script[contains(text(), 'randomMainProductId')]");
                    if (scriptNode != null)
                    {
                        string scriptContent = scriptNode.InnerText;
                        var match = Regex.Match(scriptContent, @"randomMainProductId\s*=\s*'([^']+)'");
                        string ProductValueId = match.Groups[1].Value;

                        var scriptDataElements = htmlDocument.DocumentNode.SelectSingleNode("//script[contains(text(), 'accessoriesTablePrice')]");
                        if (scriptDataElements != null)
                        {
                            scriptContent = scriptDataElements.InnerText;

                            int startIndex = scriptContent.IndexOf("accessoriesTablePrice = ") + "accessoriesTablePrice = ".Length;
                            int endIndex = scriptContent.IndexOf("\n", startIndex);
                            string accessoriesJson = scriptContent.Substring(startIndex, endIndex - 1 - startIndex).Trim().UrlCorrection().ToUtf8();

                            JObject jsonObject = JObject.Parse(accessoriesJson);
                            if (jsonObject.TryGetValue(ProductValueId, out JToken jsonProductDetails))
                            {
                                var productInfo = jsonProductDetails.ToString();
                                PershiaMobile_Product? productItems = JsonConvert.DeserializeObject<PershiaMobile_Product>(productInfo);
                                if (productItems != null)
                                {
                                    if (!productItems.IsOutOfStock() && productItems.AvailableQuantity > 0)
                                    {
                                        var buttonNode = htmlDocument.DocumentNode.SelectSingleNode("//button[@data-button-action='add-to-cart']");
                                        if (buttonNode != null)
                                        {
                                            bool isDisabled = buttonNode.Attributes["disabled"] != null;
                                            if (!isDisabled) 
                                            {
                                                #region Title
                                                string titleFa = productItems.Name;
                                                string titleEn = "";
                                                var titleInfo = htmlDocument.DocumentNode.SelectSingleNode("//div[@itemprop='sku']/h2");
                                                if (titleInfo != null)
                                                {
                                                    titleEn = titleInfo.InnerText.Trim();
                                                }
                                                Dictionary<string, string> titles = new()
                                                {
                                                    { "fa", titleFa },
                                                    { "en", titleEn }
                                                };
                                                #endregion

                                                #region Category
                                                string category = "";
                                                #endregion

                                                #region Brand
                                                string brand = "";
                                                #endregion

                                                foreach (KeyValuePair<string, PershiaMobile_Combinations> entry in productItems.Combinations.Where(c => c.Value.Price != 0).ToDictionary(c => c.Key, c => c.Value))
                                                {
                                                    var dataInfo = entry.Value.Name.Split("-");

                                                    #region color
                                                    string color = dataInfo[0].Trim();
                                                    #endregion

                                                    #region Warranty
                                                    string warranty = dataInfo[1].Trim();
                                                    #endregion

                                                    #region Price
                                                    string productPriceUnit = "تومان";
                                                    long productPrice = entry.Value.Price;
                                                    long productPriceWithDiscount = 0;
                                                    int productPriceDiscountPercent = 0;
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
                    if (!words.Any(w => msg.ToLower().Contains(w)))
                    {
                        find = true;
                    }
                }
                catch (Exception ex)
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
