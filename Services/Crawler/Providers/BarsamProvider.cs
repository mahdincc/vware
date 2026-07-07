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
    public class BarsamProvider : BaseProvider, IShopFactory, ICancellableShopFactory
    {
        #region Fields and Variables
        public string Name => "برسام";

        public ConsoleColor Color => ConsoleColor.DarkRed;

        public string BaseUrl => "https://barsamgd.com/";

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
                    products = await GetDataSeleniumAsync(url, options, cancellationToken);
                    break;
                case CrawlerMethod.HtmlAgilityPack:
                    products = await GetDataHtmlAgilityPackAsync(url, options, cancellationToken);
                    break;
            }
            return products;
        }
        #endregion

        #region Methods
        private async Task<List<ProductShopViewModel>> GetDataSeleniumAsync(string url, CrawlerOptions options, CancellationToken cancellationToken = default)
        {
            url = url.UrlCorrection();
            List<ProductShopViewModel> products = new List<ProductShopViewModel>();

            if (!url.Contains(BaseUrl))
            {
                url = BaseUrl + url;
            }

            CrawlerLocators locators = new CrawlerLocators
            {
                ByMain = By.XPath("//div[@class='pro_meta_title']"),
                ByUnavailable = By.XPath("//div[@class='zero_quantity']"),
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

                IWebElement productInfoElement = driver.FindElement(By.XPath("//form[@class='variations_form cart']"));

                string? productInfo = productInfoElement.GetAttribute("data-product_variations");
                if (!productInfo.IsNullOrEmpty())
                {
                    #region Color List
                    Dictionary<string, string> colorDictionary = new();
                    IReadOnlyCollection<IWebElement> colorElements = driver.FindElements(By.XPath("//div[contains(@class, 'AvinaVS-type-color')]/span"));
                    foreach (var colorElement in colorElements)
                    {
                        string enColor = colorElement.GetAttribute("data-term").Trim().UrlCorrection().ToUtf8();
                        string faColor = colorElement.GetAttribute("aria-label").Trim().UrlCorrection().ToUtf8();
                        colorDictionary.Add(enColor, faColor);
                    }
                    #endregion

                    productInfo = productInfo.UrlCorrection().ToUtf8();
                    List<BarsamModel> productItems = JsonConvert.DeserializeObject<List<BarsamModel>>(productInfo);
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
            catch (OperationCanceledException)
            {
                throw;
            }
            catch (Exception ex)
            {
                LogProviderError(Name, url, ex);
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

            try
            {
                var html = await SharedHttpClient.GetStringAsync(url, cancellationToken);
                var htmlDocument = new HtmlDocument();
                htmlDocument.LoadHtml(html);
                //var error404 = htmlDocument.DocumentNode.SelectSingleNode("//body[contains(@class, 'error404')]");
                var unavailableElement = htmlDocument.DocumentNode.SelectSingleNode("//div[@class='zero_quantity']");
                if (unavailableElement == null)
                {
                    var main = htmlDocument.DocumentNode.SelectSingleNode("//h1[@class='product_title entry-title']");
                    if (main != null)
                    {
                        var inputNode = htmlDocument.DocumentNode.SelectSingleNode("//input[@type='hidden' and @name='product_id']");
                        if (inputNode != null)
                        {
                            // Get the value attribute
                            string productID = inputNode.GetAttributeValue("value", string.Empty);
                            if (productID != null)
                            {
                                #region Title
                                var titles = GetName(htmlDocument);
                                #endregion

                                #region Category
                                string category = GetCategory(htmlDocument);
                                #endregion

                                #region Brand
                                string brand = "";
                                var BrandElement = htmlDocument.DocumentNode.SelectSingleNode("//tr[contains(@class, 'woocommerce-product-attributes-item--attribute_pa_brand')]/td/p/a");
                                if (BrandElement != null)
                                {
                                    brand = BrandElement.InnerText.Trim();
                                }
                                #endregion

                                #region Color List
                                Dictionary<string, string> colorDictionary = new();
                                List<string> colorListDecode = new();

                                HtmlNodeCollection colorElements = htmlDocument.DocumentNode.SelectNodes("//select[@id='pa_color']/option");
                                if (colorElements != null && colorElements.Count > 0)
                                {
                                    foreach (var colorElement in colorElements)
                                    {
                                        string enColor = colorElement.GetAttributeValue("value", string.Empty).Trim();
                                        if (enColor != string.Empty)
                                        {
                                            colorListDecode.Add(enColor);
                                            enColor = enColor.UrlCorrection().ToUtf8();
                                            string faColor = colorElement.InnerText.Trim();
                                            faColor = faColor.UrlCorrection().ToUtf8();
                                            colorDictionary.Add(enColor, faColor);
                                        }
                                    }
                                }
                                #endregion

                                var productInfoElement = htmlDocument.DocumentNode.SelectSingleNode("//form[@class='variations_form cart']");
                                string? productInfo = productInfoElement.GetAttributeValue("data-product_variations", string.Empty);
                                if (!productInfo.IsNullOrEmpty() && productInfo != "false")
                                {
                                    productInfo = productInfo.UrlCorrection().ToUtf8().Replace("&quot;", "\"");
                                    List<BarsamModel> productItems = JsonConvert.DeserializeObject<List<BarsamModel>>(productInfo);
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
                                else
                                {
                                    var selectNode = htmlDocument.DocumentNode.SelectSingleNode("//select[@id='pa_guaranty']");
                                    if (selectNode != null)
                                    {
                                        var selectedOption = selectNode.SelectSingleNode(".//option[@selected='selected']");
                                        if (selectedOption != null)
                                        {
                                            string gaValue = selectedOption.GetAttributeValue("value", string.Empty);
                                            if (!gaValue.IsNullOrEmpty())
                                            {
                                                
                                                foreach (var caValue in colorListDecode)
                                                {
                                                    try
                                                    {
                                                        var request = new HttpRequestMessage(HttpMethod.Post, "https://barsamgd.com/?wc-ajax=get_variation");
                                                        request.Headers.Add("User-Agent", "Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/120.0.0.0 Safari/537.36");
                                                        var content = new MultipartFormDataContent
                                                        {
                                                            { new StringContent(gaValue), "attribute_pa_guaranty" },
                                                            { new StringContent(caValue), "attribute_pa_color" },
                                                            { new StringContent(productID), "product_id" }
                                                        };
                                                        request.Content = content;
                                                        var response = await SharedHttpClient.SendAsync(request, cancellationToken);
                                                        response.EnsureSuccessStatusCode();
                                                        var result = await response.Content.ReadAsStringAsync();
                                                        BarsamModel productItem = JsonConvert.DeserializeObject<BarsamModel>(result);

                                                        #region color
                                                        string color = caValue.Trim().UrlCorrection().ToUtf8().Replace("-", " ");
                                                        #endregion

                                                        #region Warranty
                                                        string warranty = productItem.Attributes.AttributePaGuaranty.Trim().UrlCorrection().ToUtf8().Replace("-", " ");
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
                                                    catch (OperationCanceledException)
                                                    {
                                                        throw;
                                                    }
                                                    catch (HttpRequestException) { }
                                                    catch (JsonException) { }
                                                }
                                            }
                                        }
                                    }
                                }
                            }
                        }  
                    }
                }
            }
            catch (OperationCanceledException)
            {
                throw;
            }
            catch (HttpRequestException ex)
            {
                var msg = $"URL: {url} - Error: {ex.Message}";
                if (!msg.Contains("404"))
                {
                    LogProviderError(Name, url, ex);
                }
            }
            catch (Exception ex)
            {
                LogProviderError(Name, url, ex);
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
                var titleFa = driver.FindElement(By.XPath("//div[@class='pro_meta_title']"));
                result.Add("fa", titleFa.Text.Trim());

                try
                {
                    var titleEn = driver.FindElement(By.XPath("//span[@class='english_title']"));
                    result.Add("en", titleEn.Text.Trim());
                }
                catch (NoSuchElementException)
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
                //IWebElement categoryElement = driver.FindElement(By.XPath("//div[contains(@class, 'pro_meta_list')]"));
                //var ddd = categoryElement.Text;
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
                var titleFa = htmlDocument.DocumentNode.SelectSingleNode("//h1[@class='product_title entry-title']");
                if (titleFa != null)
                {
                    result.Add("fa", titleFa.InnerText.Trim());
                }
                else
                {
                    result.Add("fa", "");
                }
                var titleEn = htmlDocument.DocumentNode.SelectSingleNode("//span[@class='en_name_pro']");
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
                var categoryElements = htmlDocument.DocumentNode.SelectNodes("//nav[@class='woocommerce-breadcrumb']/a");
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
