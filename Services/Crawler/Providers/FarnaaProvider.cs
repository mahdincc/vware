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
using System.Threading;

namespace Crawler.Providers
{
    public class FarnaaProvider : BaseProvider, IShopFactory, ICancellableShopFactory
    {
        #region Fields and Variables
        public string Name => "فرنا";

        public ConsoleColor Color => ConsoleColor.DarkMagenta;

        public string BaseUrl => "https://farnaa.com/";

        public bool IsActive { get; set; }

        public CrawlerOptions? Options { get; set; }

        public string? Username => null;

        public string? Password => null;
        #endregion

        #region Main Methods
        public Task<List<ProductShopViewModel>> GetDataAsync(string url)
        {
            return GetDataAsync(url, CancellationToken.None);
        }

        public async Task<List<ProductShopViewModel>> GetDataAsync(string url, CancellationToken cancellationToken)
        {
            List<ProductShopViewModel> products = new List<ProductShopViewModel>();
            var options = Options ?? new CrawlerOptions();
            switch (options.Method)
            {
                case CrawlerMethod.Selenium:
                    products = await GetDataSeleniumAsync(url, options);
                    break;
                case CrawlerMethod.HtmlAgilityPack:
                    products = await GetDataHtmlAgilityPackAsync(url, options, cancellationToken);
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
                ByMain = By.XPath("//div[@class='info-title']/span[@class='title']/h1"),
                ByUnavailable = By.XPath("//meta[@name='availability' and @content='outofstock']"),
                ByError404 = By.XPath("//img[contains(@src, 'images/error-404')]")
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


                IReadOnlyCollection<IWebElement> colorElements = driver.FindElements(By.XPath("//ul[@class='js-product-variants']/li/label/input"));
                foreach (var colorElement in colorElements)
                {
                    string color = colorElement.GetAttribute("data-id").Trim();

                    IJavaScriptExecutor executor = (IJavaScriptExecutor)driver;
                    executor.ExecuteScript("arguments[0].click();", colorElement);
                    await Task.Delay(500);

                    #region Warranty
                    IWebElement warrantyElement = driver.FindElement(By.XPath("//span[@class='c-product_seller-row-guarantee']"));
                    string warranty = warrantyElement.Text.Trim();
                    #endregion

                    #region Price
                    string productPriceUnit = "تومان";
                    long productPrice = 0;
                    int productPriceDiscountPercent = 0;
                    long productPriceWithDiscount = 0;

                    IWebElement priceElement = driver.FindElement(By.XPath("//div[@class='price-product']"));
                    var priceInfoList = priceElement.Text.Split(new string[] { Environment.NewLine }, StringSplitOptions.None);

                    productPrice = long.Parse(priceInfoList[1].Replace(productPriceUnit, "").Replace(",", "").Trim().PersianToEnglish());

                    if (priceInfoList.Length > 2)
                    {
                        productPriceWithDiscount = long.Parse(priceInfoList[2].Replace(productPriceUnit, "").Replace(",", "").Trim().PersianToEnglish());
                        productPriceDiscountPercent = ToolsHelper.GetPercentage(productPrice, productPriceWithDiscount);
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

        private async Task<List<ProductShopViewModel>> GetDataHtmlAgilityPackAsync(string url, CrawlerOptions options, CancellationToken cancellationToken = default)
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
                cancellationToken.ThrowIfCancellationRequested();
                cnt++;
                try
                {
                    var html = await SharedHttpClient.GetStringAsync(url, cancellationToken);
                    var htmlDocument = new HtmlDocument();
                    htmlDocument.LoadHtml(html);

                    find = true;

                    //var error404 = htmlDocument.DocumentNode.SelectSingleNode("//img[contains(@src, 'images/error-404')]");
                    var unavailableElement = htmlDocument.DocumentNode.SelectSingleNode("//meta[@name='availability' and @content='outofstock']");
                    if (unavailableElement == null)
                    {
                        var main = htmlDocument.DocumentNode.SelectSingleNode("//div[@class='info-title']/span[@class='title']/h1");
                        if (main != null)
                        {
                            #region Title
                            var titles = GetName(htmlDocument);
                            #endregion

                            #region Category
                            string category = GetCategory(htmlDocument);
                            #endregion

                            var scriptNode = htmlDocument.DocumentNode.SelectSingleNode("//script[contains(text(), 'var variants')]");
                            if (scriptNode != null)
                            {
                                string scriptContent = scriptNode.InnerText;
                                int startIndex = scriptContent.IndexOf("var variants = ") + "var variants = ".Length;
                                int endIndex = scriptContent.IndexOf(";", startIndex);
                                string productInfo = scriptContent.Substring(startIndex, endIndex - startIndex).Trim().UrlCorrection().ToUtf8();

                                List<FarnaaModel>? productItems = JsonConvert.DeserializeObject<List<FarnaaModel>>(productInfo);
                                if (productItems != null)
                                {
                                    #region Brand
                                    string brand = "";
                                    var scriptElement = htmlDocument.DocumentNode.SelectSingleNode("//script[@type='application/ld+json' and contains(text(), 'brand')]");
                                    if (scriptElement != null) 
                                    {
                                        var brandModel = JsonConvert.DeserializeObject<FarnaaModel_Product>(scriptElement.InnerText.Trim());
                                        if (brandModel != null) 
                                        {
                                            brand = brandModel.Brand.Name;
                                        }
                                    }
                                    #endregion

                                    foreach (var productItem in productItems)
                                    {
                                        #region color
                                        string color = productItem.Color;
                                        #endregion

                                        #region Warranty
                                        string warranty = productItem.Warranty;
                                        #endregion

                                        #region Price
                                        string productPriceUnit = "تومان";
                                        long productPrice = productItem.Price;
                                        long productPriceWithDiscount = productItem.PriceWithDiscount;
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
                    else
                    {
                        var titles = GetName(htmlDocument);
                        var category = GetCategory(htmlDocument);

                        string brand = "";
                        var scriptElement = htmlDocument.DocumentNode.SelectSingleNode("//script[@type='application/ld+json' and contains(text(), 'brand')]");
                        if (scriptElement != null)
                        {
                            var brandModel = JsonConvert.DeserializeObject<FarnaaModel_Product>(scriptElement.InnerText.Trim());
                            if (brandModel != null)
                            {
                                brand = brandModel.Brand.Name;
                            }
                        }

                        products.Add(new ProductShopViewModel()
                        {
                            Name = titles["fa"],
                            EnName = titles["en"],
                            Category = category,
                            Brand = brand,
                            Color = "",
                            Seller = this.Name,
                            DeliveryType = "",
                            Warranty = "",
                            Price = 0,
                            PriceWithDiscount = 0,
                            PriceDiscountPercent = 0,
                            PriceUnit = "تومان",
                            Link = url,
                            IsInBox = false,
                            Status = "Unavailable"
                        });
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
                        LogProviderError(Name, url, ex);
                    }

                    if (!IsRetryableError(msg))
                    {
                        find = true;
                    }
                }
                catch (OperationCanceledException)
                {
                    throw;
                }
                catch (Exception ex)
                {
                    var msg = $"URL: {url} - Error: {ex.Message}";
                    if (ex.InnerException != null && !string.IsNullOrEmpty(ex.InnerException.Message))
                    {
                        msg += ", Inner: " + ex.InnerException.Message;
                    }
                    LogProviderError(Name, url, ex);

                    if (!IsRetryableError(msg))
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
                    await Task.Delay((int)(options.Delay * 1000), cancellationToken);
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
                var titleFa = driver.FindElement(By.XPath("//div[@class='info-title']/span[@class='title']/h1"));
                result.Add("fa", titleFa.Text.Trim());

                try
                {
                    var titleEn = driver.FindElement(By.XPath("//div[@class='info-title']/span[@class='category']/p"));
                    result.Add("en", titleEn.Text.Trim());
                }
                catch
                {
                    result.Add("en", "");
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
                IReadOnlyCollection<IWebElement> categoryElements = driver.FindElements(By.XPath("//ul[@class='box-address']/li"));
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
                var titleFa = htmlDocument.DocumentNode.SelectSingleNode("//div[@class='info-title']/span[@class='title']/h1");
                if (titleFa != null)
                {
                    result.Add("fa", titleFa.InnerText.Trim());
                }
                else
                {
                    result.Add("fa", "");
                }
                var titleEn = htmlDocument.DocumentNode.SelectSingleNode("//div[@class='info-title']/span[@class='category']/p");
                if (titleEn != null)
                {
                    result.Add("en", titleEn.InnerText.Trim());
                }
                else
                {
                    result.Add("en", "");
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

        private string GetCategory(HtmlDocument htmlDocument)
        {
            string result = "";
            try
            {
                var categoryElements = htmlDocument.DocumentNode.SelectNodes("//ul[@class='box-address']/li");
                result = categoryElements.Skip(1).First().InnerText.Trim();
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
