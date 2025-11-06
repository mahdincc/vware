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
using OpenQA.Selenium;
using OpenQA.Selenium.Chrome;
using OpenQA.Selenium.Support.UI;

namespace Crawler.Providers
{
    public class AvaneedProvider : BaseProvider, IShopFactory
    {
        #region Fields and Variables
        public string Name => "آوانید";

        public ConsoleColor Color => ConsoleColor.DarkYellow;

        public string BaseUrl => "https://avaneed.com/";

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
                ByMain = By.XPath("//h1[@class='product_title entry-title wd-entities-title']"),
                ByUnavailable = By.XPath("//p[@class='stock out-of-stock']"),
                ByError404 = By.CssSelector("body[class*='error404']")
            };
            var driver = await InitializeCrawler(url, options, locators);
            if (driver == null)
            {
                return products;
            }
            try
            {
                #region Title
                var titles = GetNameSelenium(driver);
                #endregion

                #region Category
                string category = GetCategorySelenium(driver);
                #endregion

                #region Warranty
                string warranty = "";
                try
                {
                    IWebElement warrantyElement = driver.FindElement(By.Id("pa_guarantee"));
                    SelectElement warrantyOptionElement = new SelectElement(warrantyElement);
                    warranty = warrantyOptionElement.SelectedOption.Text.Trim();
                }
                catch { }
                #endregion

                IReadOnlyCollection<IWebElement> colorElements = driver.FindElements(By.XPath("//div[contains(@class, 'wd-enabled')]"));
                foreach (var colorElement in colorElements)
                {
                    #region color
                    string color = colorElement.GetAttribute("data-title").Trim();
                    #endregion

                    //wd-price-outside

                    IJavaScriptExecutor executor = (IJavaScriptExecutor)driver;
                    executor.ExecuteScript("arguments[0].click();", colorElement);
                    await Task.Delay(500);

                    #region Price
                    string productPriceUnit = "تومان";
                    long productPrice = 0;
                    int productPriceDiscountPercent = 0;
                    long productPriceWithDiscount = 0;
                    try
                    {
                        var priceElement = driver.FindElement(By.XPath("//p[@class='price']"));
                        var priceInfoList = priceElement.Text.Split(new string[] { Environment.NewLine }, StringSplitOptions.None);

                        productPrice = long.Parse(priceInfoList[0].Replace(productPriceUnit, "").Replace(",", "").Trim());
                        productPriceWithDiscount = long.Parse(priceInfoList[1].Replace(productPriceUnit, "").Replace(",", "").Trim());
                        productPriceDiscountPercent = ToolsHelper.GetPercentage(productPrice, productPriceWithDiscount);
                    }
                    catch
                    {
                        var priceElement = driver.FindElement(By.XPath("//p[@class='price']/span[@class='woocommerce-Price-amount amount']"));
                        productPrice = long.Parse(priceElement.Text.Replace(productPriceUnit, "").Replace(",", "").Trim());
                    }
                    #endregion

                    ProductShopViewModel product = new ProductShopViewModel()
                    {
                        Name = titles["fa"],
                        EnName = titles["en"],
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
                    //var error404 = htmlDocument.DocumentNode.SelectSingleNode("//body[contains(@class, 'error404')]");
                    var unavailableElement = htmlDocument.DocumentNode.SelectSingleNode("//p[@class='stock out-of-stock']");
                    if (unavailableElement == null)
                    {
                        var main = htmlDocument.DocumentNode.SelectSingleNode("//h1[@class='product_title entry-title wd-entities-title']");
                        if (main != null)
                        {
                            #region Title
                            var titles = GetName(htmlDocument);
                            #endregion

                            #region Category
                            string category = GetCategory(url, htmlDocument);
                            #endregion

                            #region Brand
                            string brand = "";
                            var metaNode = htmlDocument.DocumentNode.SelectSingleNode("//meta[@property='product:brand']");
                            if (metaNode != null)
                            {
                                brand = metaNode.GetAttributeValue("content", string.Empty);
                            }
                            #endregion

                            var productInfoElement = htmlDocument.DocumentNode.SelectSingleNode("//form[contains(@class, 'variations_form cart')]");
                            string? productInfo = productInfoElement.GetAttributeValue("data-product_variations", string.Empty);
                            if (!productInfo.IsNullOrEmpty())
                            {
                                #region Color List
                                Dictionary<string, string> colorDictionary = new();
                                HtmlNodeCollection colorElements = htmlDocument.DocumentNode.SelectNodes("//div[@data-id='pa_body-color']/div");
                                foreach (var colorElement in colorElements)
                                {
                                    string enColor = colorElement.GetAttributeValue("data-value", string.Empty).Trim().UrlCorrection().ToUtf8();
                                    string faColor = colorElement.GetAttributeValue("data-title", string.Empty).Trim().UrlCorrection().ToUtf8();
                                    colorDictionary.Add(enColor, faColor);
                                }
                                #endregion

                                productInfo = productInfo.UrlCorrection().ToUtf8().Replace("&quot;", "\"");
                                List<AvaneedModel> productItems = JsonConvert.DeserializeObject<List<AvaneedModel>>(productInfo);
                                if (productItems != null)
                                {
                                    foreach (var productItem in productItems)
                                    {
                                        #region color
                                        string color = productItem.Attributes.AttributePaColor.Trim();
                                        if (!color.IsNullOrEmpty() && colorDictionary.Count > 0)
                                        {
                                            if (colorDictionary.ContainsKey(color))
                                            {
                                                color = colorDictionary[color];
                                            }
                                        }
                                        #endregion

                                        #region Warranty
                                        string warranty = productItem.Attributes.AttributePaGuaranty.Trim().Replace("-", " ");
                                        #endregion

                                        #region Price
                                        string productPriceUnit = "تومان";
                                        long productPrice = productItem.DisplayRegularPrice;
                                        long productPriceWithDiscount = productItem.DisplayPrice;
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

        #region Selenium Get Data Methods
        private Dictionary<string, string> GetNameSelenium(ChromeDriver driver)
        {
            Dictionary<string, string> result = new Dictionary<string, string>();
            try
            {
                var titleFa = driver.FindElement(By.XPath("//h1[@class='product_title entry-title wd-entities-title']"));
                result.Add("fa", titleFa.Text.Trim());

                try
                {
                    var titleEn = driver.FindElement(By.XPath("//div[@class='woocommerce-product-details__short-description']/h2/span"));
                    result.Add("en", titleEn.Text.Trim());
                }
                catch
                {
                    try
                    {
                        var titleEn = driver.FindElement(By.XPath("//div[@class='woocommerce-product-details__short-description']/h4/span"));
                        result.Add("en", titleEn.Text.Trim());
                    }
                    catch
                    {
                        result.Add("en", "");
                    }
                }
            }
            catch (Exception ex)
            {
                var msg = ex.Message;
                if (ex.InnerException != null && !string.IsNullOrEmpty(ex.InnerException.Message))
                {
                    msg += ", Inner: " + ex.InnerException.Message;
                }
                Serilog.Log.Error($"{GetThis()}: {msg}");
            }
            return result;
        }

        private string GetCategorySelenium(ChromeDriver driver)
        {
            string result = "";
            try
            {
                IReadOnlyCollection<IWebElement> categoryElements = driver.FindElements(By.XPath("//nav[@class='woocommerce-breadcrumb']/a"));
                result = categoryElements.Skip(1).First().Text.Trim();
            }
            catch (Exception ex)
            {
                var msg = ex.Message;
                if (ex.InnerException != null && !string.IsNullOrEmpty(ex.InnerException.Message))
                {
                    msg += ", Inner: " + ex.InnerException.Message;
                }
                Serilog.Log.Error($"{GetThis()}: {msg}");
            }
            return result;
        }
        #endregion

        #region HtmlAgilityPack Get Data Methods
        private Dictionary<string, string> GetName(HtmlDocument htmlDocument)
        {
            Dictionary<string, string> result = new Dictionary<string, string>();
            try
            {
                var titleFa = htmlDocument.DocumentNode.SelectSingleNode("//h1[@class='product_title entry-title wd-entities-title']");
                if (titleFa != null)
                {
                    result.Add("fa", titleFa.InnerText.Trim());
                }
                else
                {
                    result.Add("fa", "");
                }
                var titleEn = htmlDocument.DocumentNode.SelectSingleNode("//div[@class='woocommerce-product-details__short-description']/h2/span");
                if (titleEn != null)
                {
                    result.Add("en", titleEn.InnerText.Trim());
                }
                else
                {
                    titleEn = htmlDocument.DocumentNode.SelectSingleNode("//div[@class='woocommerce-product-details__short-description']/h4/span");
                    if (titleEn != null)
                    {
                        result.Add("en", titleEn.InnerText.Trim());
                    }
                    else
                    {
                        result.Add("en", "");
                    }
                }
            }
            catch (Exception ex)
            {
                var msg = ex.Message;
                if (ex.InnerException != null && !string.IsNullOrEmpty(ex.InnerException.Message))
                {
                    msg += ", Inner: " + ex.InnerException.Message;
                }
                Serilog.Log.Error($"{GetThis()}: {msg}");
            }
            return result;
        }

        private string GetCategory(string url, HtmlDocument htmlDocument)
        {
            string result = "";
            try
            {
                var categoryElements = htmlDocument.DocumentNode.SelectNodes("//nav[@class='wd-breadcrumbs woocommerce-breadcrumb']/span/a");
                result = categoryElements.Skip(1).First().InnerText.Trim();
                if(result == "تمام لوازم جانبی")
                {
                    result = categoryElements.Skip(2).First().InnerText.Trim();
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
            return result;
        }
        #endregion
    }
}
