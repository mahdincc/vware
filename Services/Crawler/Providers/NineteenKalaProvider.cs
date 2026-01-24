using Crawler.Base;
using Crawler.Helper;
using Crawler.Interfaces;
using Crawler.Models.Domains;
using Domains.Enums;
using Domains.Models.Crawler;
using Domains.ViewModels;
using GiliX.Common;
using HtmlAgilityPack;
using OpenQA.Selenium;
using System.Text.RegularExpressions;
using System.Web;

namespace Crawler.Providers
{
    public class NineteenKalaProvider : BaseProvider, IShopFactory
    {
        #region Fields and Variables
        public string Name => "19کالا";

        public ConsoleColor Color => ConsoleColor.DarkYellow;

        public string BaseUrl => "https://www.19kala.com/";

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
                ByMain = By.CssSelector("ul.price li.price-new"),
                ByUnavailable = By.CssSelector("div.out-of-stock, p.out-of-stock"),
                ByError404 = By.CssSelector("div.error-page, .route-error-not-found")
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

                #region Brand
                string brand = GetBrandSelenium(driver);
                #endregion

                #region Colors
                IReadOnlyCollection<IWebElement> colorElements = driver.FindElements(By.CssSelector("div[id^='option-'][option='67'] input[type='radio'], div.option-radio[option='67'] input[type='radio']"));

                if (colorElements.Count == 0)
                {
                    // Try alternative selector for color options
                    colorElements = driver.FindElements(By.XPath("//div[contains(@class, 'option-radio')]//label[contains(text(), 'رنگ')]/following-sibling::div//input[@type='radio']"));
                }

                if (colorElements.Count == 0)
                {
                    // No color options, get single product data
                    var productData = GetProductDataSelenium(driver, url, titles, category, brand, "");
                    if (productData != null)
                    {
                        products.Add(productData);
                    }
                }
                else
                {
                    foreach (var colorElement in colorElements)
                    {
                        try
                        {
                            // Get color name from label
                            string color = "";
                            var parentLabel = colorElement.FindElement(By.XPath("./parent::label"));
                            if (parentLabel != null)
                            {
                                color = parentLabel.Text.Trim();
                            }

                            // Click on color option
                            IJavaScriptExecutor executor = (IJavaScriptExecutor)driver;
                            executor.ExecuteScript("arguments[0].click();", colorElement);
                            await Task.Delay(500);

                            var productData = GetProductDataSelenium(driver, url, titles, category, brand, color);
                            if (productData != null)
                            {
                                products.Add(productData);
                            }
                        }
                        catch (Exception ex)
                        {
                            Serilog.Log.Warning($"{GetThis()}: Error processing color variant - {ex.Message}");
                        }
                    }
                }
                #endregion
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
                try
                {
                    var html = await SharedHttpClient.GetStringAsync(url);
                    var htmlDocument = new HtmlDocument();
                    htmlDocument.LoadHtml(html);

                    find = true;

                    // Check for out of stock
                    var unavailableElement = htmlDocument.DocumentNode.SelectSingleNode("//div[contains(@class, 'out-of-stock')] | //p[contains(@class, 'out-of-stock')]");
                    if (unavailableElement == null)
                    {
                        // Check for price element (main indicator of product page)
                        var priceElement = htmlDocument.DocumentNode.SelectSingleNode("//ul[@class='price']/li[@class='price-new'] | //li[@class='price-new']");
                        if (priceElement != null)
                        {
                            #region Title
                            var titles = GetName(htmlDocument);
                            #endregion

                            #region Category
                            string category = GetCategory(htmlDocument);
                            #endregion

                            #region Brand
                            string brand = GetBrand(htmlDocument);
                            #endregion

                            #region Colors and Product Data
                            // Get color options - look for radio buttons in color option div
                            var colorOptionNodes = htmlDocument.DocumentNode.SelectNodes("//div[contains(@class, 'option-radio')]//label[contains(@class, 'control-label') and contains(text(), 'رنگ')]/parent::div//input[@type='radio']");

                            if (colorOptionNodes == null || colorOptionNodes.Count == 0)
                            {
                                // Try alternative selector
                                colorOptionNodes = htmlDocument.DocumentNode.SelectNodes("//div[@option='67']//input[@type='radio']");
                            }

                            if (colorOptionNodes == null || colorOptionNodes.Count == 0)
                            {
                                // No color options, get single product
                                var productData = GetProductData(htmlDocument, url, titles, category, brand, "");
                                if (productData != null)
                                {
                                    products.Add(productData);
                                }
                            }
                            else
                            {
                                foreach (var colorNode in colorOptionNodes)
                                {
                                    // Get color name from parent label
                                    string color = "";
                                    var parentLabel = colorNode.ParentNode;
                                    if (parentLabel != null && parentLabel.Name == "label")
                                    {
                                        color = HtmlEntity.DeEntitize(parentLabel.InnerText).Trim();
                                        // Remove any HTML tags and get just the text
                                        color = Regex.Replace(color, "<.*?>", "").Trim();
                                    }

                                    var productData = GetProductData(htmlDocument, url, titles, category, brand, color);
                                    if (productData != null)
                                    {
                                        productData.Color = color;
                                        products.Add(productData);
                                    }
                                }
                            }
                            #endregion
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
                    if (!words.Any(w => msg.ToLower().Contains(w)))
                    {
                        find = true;
                    }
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
        private ProductShopViewModel? GetProductDataSelenium(OpenQA.Selenium.Chrome.ChromeDriver driver, string url, Dictionary<string, string> titles, string category, string brand, string color)
        {
            try
            {
                #region Price
                string productPriceUnit = "تومان";
                long productPrice = 0;
                long productPriceWithDiscount = 0;
                int productPriceDiscountPercent = 0;

                try
                {
                    var priceOldElement = driver.FindElement(By.CssSelector("li.price-old span.itrobo, li.price-old"));
                    string priceOldText = priceOldElement.Text.Replace(productPriceUnit, "").Replace(",", "").Trim().PersianToEnglish();
                    productPrice = long.Parse(priceOldText);
                }
                catch { }

                try
                {
                    var priceNewElement = driver.FindElement(By.CssSelector("li.price-new span.itrobo, li.price-new"));
                    string priceNewText = priceNewElement.Text.Replace(productPriceUnit, "").Replace(",", "").Trim().PersianToEnglish();
                    productPriceWithDiscount = long.Parse(priceNewText);
                }
                catch { }

                if (productPrice == 0 && productPriceWithDiscount > 0)
                {
                    productPrice = productPriceWithDiscount;
                }
                else if (productPrice > 0 && productPriceWithDiscount == 0)
                {
                    productPriceWithDiscount = productPrice;
                }

                if (productPrice > 0 && productPriceWithDiscount > 0)
                {
                    productPriceDiscountPercent = ToolsHelper.GetPercentage(productPrice, productPriceWithDiscount);
                }
                #endregion

                #region Warranty
                string warranty = "";
                try
                {
                    var warrantyElement = driver.FindElement(By.CssSelector("div[option='52'] input[type='radio']:checked + span, div[option='52'] label.radioActive"));
                    warranty = warrantyElement.Text.Trim();
                }
                catch
                {
                    try
                    {
                        var warrantyElements = driver.FindElements(By.CssSelector("div[option='52'] label"));
                        if (warrantyElements.Count > 0)
                        {
                            warranty = warrantyElements.First().Text.Trim();
                        }
                    }
                    catch { }
                }
                #endregion

                return new ProductShopViewModel()
                {
                    Name = titles.GetValueOrDefault("fa", ""),
                    EnName = titles.GetValueOrDefault("en", ""),
                    Category = category,
                    Brand = brand,
                    Color = color,
                    Seller = this.Name,
                    DeliveryType = "ارسال فوری",
                    Warranty = warranty,
                    Price = productPrice,
                    PriceWithDiscount = productPriceWithDiscount,
                    PriceDiscountPercent = productPriceDiscountPercent,
                    PriceUnit = productPriceUnit,
                    Link = url,
                    IsInBox = true
                };
            }
            catch (Exception ex)
            {
                Serilog.Log.Warning($"{GetThis()}: Error getting product data - {ex.Message}");
                return null;
            }
        }

        private Dictionary<string, string> GetNameSelenium(OpenQA.Selenium.Chrome.ChromeDriver driver)
        {
            Dictionary<string, string> result = new Dictionary<string, string>();
            try
            {
                // Try to get title from og:title meta tag
                try
                {
                    var ogTitleElement = driver.FindElement(By.CssSelector("meta[property='og:title']"));
                    var ogTitle = ogTitleElement.GetAttribute("content");
                    if (!string.IsNullOrEmpty(ogTitle))
                    {
                        result.Add("fa", ogTitle.Trim());
                    }
                }
                catch
                {
                    // Fallback to page title
                    var pageTitle = driver.Title;
                    if (!string.IsNullOrEmpty(pageTitle))
                    {
                        // Remove site name from title
                        pageTitle = pageTitle.Split('|')[0].Trim();
                        result.Add("fa", pageTitle);
                    }
                }

                // Try to get English name from h2 or breadcrumb
                try
                {
                    var enNameElement = driver.FindElement(By.CssSelector("h2.product-name-en, .product-info h2"));
                    result.Add("en", enNameElement.Text.Trim());
                }
                catch
                {
                    result.TryAdd("en", "");
                }

                result.TryAdd("fa", "");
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

        private string GetCategorySelenium(OpenQA.Selenium.Chrome.ChromeDriver driver)
        {
            string result = "";
            try
            {
                var categoryElements = driver.FindElements(By.CssSelector("ul.breadcrumb li a, .breadcrumb a"));
                if (categoryElements.Count > 1)
                {
                    result = categoryElements.Skip(1).First().Text.Trim();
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

        private string GetBrandSelenium(OpenQA.Selenium.Chrome.ChromeDriver driver)
        {
            string result = "";
            try
            {
                var brandElement = driver.FindElement(By.CssSelector("a.brand-image img, .manufacturer-logo img"));
                result = brandElement.GetAttribute("alt")?.Trim() ?? "";
            }
            catch
            {
                try
                {
                    var brandLinkElement = driver.FindElement(By.CssSelector("a.brand-image, a[href*='manufacturer']"));
                    result = brandLinkElement.GetAttribute("title")?.Trim() ?? "";
                }
                catch { }
            }
            return result;
        }
        #endregion

        #region HtmlAgilityPack Get Data Methods
        private ProductShopViewModel? GetProductData(HtmlDocument htmlDocument, string url, Dictionary<string, string> titles, string category, string brand, string color)
        {
            try
            {
                #region Price
                string productPriceUnit = "تومان";
                long productPrice = 0;
                long productPriceWithDiscount = 0;
                int productPriceDiscountPercent = 0;

                var priceOldNode = htmlDocument.DocumentNode.SelectSingleNode("//li[@class='price-old']//span[@class='itrobo'] | //li[@class='price-old']");
                if (priceOldNode != null)
                {
                    string priceText = HtmlEntity.DeEntitize(priceOldNode.InnerText)
                        .Replace(productPriceUnit, "")
                        .Replace(",", "")
                        .Trim()
                        .PersianToEnglish();
                    long.TryParse(priceText, out productPrice);
                }

                var priceNewNode = htmlDocument.DocumentNode.SelectSingleNode("//li[@class='price-new']//span[@class='itrobo'] | //li[@class='price-new']");
                if (priceNewNode != null)
                {
                    string priceText = HtmlEntity.DeEntitize(priceNewNode.InnerText)
                        .Replace(productPriceUnit, "")
                        .Replace(",", "")
                        .Trim()
                        .PersianToEnglish();
                    long.TryParse(priceText, out productPriceWithDiscount);
                }

                if (productPrice == 0 && productPriceWithDiscount > 0)
                {
                    productPrice = productPriceWithDiscount;
                }
                else if (productPrice > 0 && productPriceWithDiscount == 0)
                {
                    productPriceWithDiscount = productPrice;
                }

                if (productPrice > 0 && productPriceWithDiscount > 0)
                {
                    productPriceDiscountPercent = ToolsHelper.GetPercentage(productPrice, productPriceWithDiscount);
                }
                #endregion

                #region Warranty
                string warranty = "";
                var warrantyNode = htmlDocument.DocumentNode.SelectSingleNode("//div[@option='52']//label[contains(@class, 'radioActive')] | //div[@option='52']//input[@type='radio'][@checked]/parent::label");
                if (warrantyNode != null)
                {
                    warranty = HtmlEntity.DeEntitize(warrantyNode.InnerText).Trim();
                }
                else
                {
                    // Get first warranty option
                    var firstWarrantyNode = htmlDocument.DocumentNode.SelectSingleNode("//div[@option='52']//label");
                    if (firstWarrantyNode != null)
                    {
                        warranty = HtmlEntity.DeEntitize(firstWarrantyNode.InnerText).Trim();
                    }
                }
                #endregion

                return new ProductShopViewModel()
                {
                    Name = titles.GetValueOrDefault("fa", ""),
                    EnName = titles.GetValueOrDefault("en", ""),
                    Category = category,
                    Brand = brand,
                    Color = color,
                    Seller = this.Name,
                    DeliveryType = "ارسال فوری",
                    Warranty = warranty,
                    Price = productPrice,
                    PriceWithDiscount = productPriceWithDiscount,
                    PriceDiscountPercent = productPriceDiscountPercent,
                    PriceUnit = productPriceUnit,
                    Link = url,
                    IsInBox = true
                };
            }
            catch (Exception ex)
            {
                Serilog.Log.Warning($"{GetThis()}: Error getting product data - {ex.Message}");
                return null;
            }
        }

        private Dictionary<string, string> GetName(HtmlDocument htmlDocument)
        {
            Dictionary<string, string> result = new Dictionary<string, string>();
            try
            {
                // Try to get title from og:title meta tag
                var ogTitleNode = htmlDocument.DocumentNode.SelectSingleNode("//meta[@property='og:title']");
                if (ogTitleNode != null)
                {
                    var ogTitle = ogTitleNode.GetAttributeValue("content", "");
                    if (!string.IsNullOrEmpty(ogTitle))
                    {
                        result.Add("fa", ogTitle.Trim());
                    }
                }

                if (!result.ContainsKey("fa"))
                {
                    // Fallback to page title
                    var titleNode = htmlDocument.DocumentNode.SelectSingleNode("//title");
                    if (titleNode != null)
                    {
                        var pageTitle = HtmlEntity.DeEntitize(titleNode.InnerText);
                        pageTitle = pageTitle.Split('|')[0].Trim();
                        result.Add("fa", pageTitle);
                    }
                }

                // Try to get English name
                var enNameNode = htmlDocument.DocumentNode.SelectSingleNode("//h2[contains(@class, 'product-name-en')] | //div[@class='product-info']//h2");
                if (enNameNode != null)
                {
                    result.Add("en", HtmlEntity.DeEntitize(enNameNode.InnerText).Trim());
                }
                else
                {
                    result.TryAdd("en", "");
                }

                result.TryAdd("fa", "");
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

        private string GetCategory(HtmlDocument htmlDocument)
        {
            string result = "";
            try
            {
                var categoryNodes = htmlDocument.DocumentNode.SelectNodes("//ul[contains(@class, 'breadcrumb')]//a | //div[contains(@class, 'breadcrumb')]//a");
                if (categoryNodes != null && categoryNodes.Count > 1)
                {
                    result = HtmlEntity.DeEntitize(categoryNodes.Skip(1).First().InnerText).Trim();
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

        private string GetBrand(HtmlDocument htmlDocument)
        {
            string result = "";
            try
            {
                var brandNode = htmlDocument.DocumentNode.SelectSingleNode("//a[contains(@class, 'brand-image')]//img | //img[contains(@class, 'manufacturer-logo')]");
                if (brandNode != null)
                {
                    result = brandNode.GetAttributeValue("alt", "").Trim();
                }

                if (string.IsNullOrEmpty(result))
                {
                    var brandLinkNode = htmlDocument.DocumentNode.SelectSingleNode("//a[contains(@class, 'brand-image')] | //a[contains(@href, 'manufacturer')]");
                    if (brandLinkNode != null)
                    {
                        result = brandLinkNode.GetAttributeValue("title", "").Trim();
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
        #endregion
    }
}
