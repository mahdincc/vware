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
using OpenQA.Selenium;
using OpenQA.Selenium.Chrome;
using OpenQA.Selenium.Interactions;
using System.Text.Json;

namespace Crawler.Providers
{
    public class GooshiShopProvider : BaseProvider, IShopFactory
    {
        #region Fields and Variables
        public string Name => "گوشی شاپ";

        public ConsoleColor Color => ConsoleColor.Blue;

        public string BaseUrl => "https://gooshishop.com/";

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
                ByMain = By.CssSelector("h1[class*='pdp-title-fa']"),
                ByUnavailable = By.CssSelector("button[class*='unavailable']"),
                ByError404 = By.CssSelector("div[class*='not-found-page']")
            };
            var driver = await InitializeCrawler(url, options, locators);
            if (driver == null)
            {
                return products;
            }

            try
            {
                var elementMapMenu = driver.FindElements(By.XPath("//li[@itemprop='itemListElement']"));
                var category = elementMapMenu?.Skip(1).First().Text.Replace("/", "").Replace("\r\n", "").Trim();
                var productNameFa = elementMapMenu?.LastOrDefault()?.Text.Replace("\r\n", "").Trim();
                var productNameEn = driver.FindElement(By.CssSelector("h2[class*='pdp-title-en']")).Text.Trim();

                var colorElements = driver.FindElements(By.XPath("//ul[@class='pdp-color-picker']/li"));
                foreach (var colorElement in colorElements)
                {
                    string color = colorElement.Text.Trim();

                    Actions actions = new Actions(driver);
                    actions.MoveToElement(colorElement);
                    actions.Perform();

                    colorElement.Click();

                    await Task.Delay(500);

                    #region Warranty Price
                    List<ProductWarrantyViewModel> warrantyPriceList = GetWarrantyPriceListSelenium(driver);
                    foreach (var warrantyPrice in warrantyPriceList)
                    {
                        if (warrantyPrice.Price != null)
                        {
                            ProductShopViewModel product = new ProductShopViewModel();
                            product.Color = color;
                            product.Warranty = warrantyPrice.Warranty;

                            product.Name = productNameFa ?? "";
                            product.EnName = productNameEn;
                            product.Category = category ?? "";
                            product.Seller = this.Name;
                            product.DeliveryType = "اکسپرس";
                            product.IsInBox = true;
                            product.Link = url;

                            #region Price
                            product.Price = warrantyPrice.Price.Price;
                            product.PriceWithDiscount = warrantyPrice.Price.PriceWithDiscount;
                            product.PriceDiscountPercent = warrantyPrice.Price.PriceDiscountPercent;
                            product.PriceUnit = warrantyPrice.Price.PriceUnit;
                            #endregion

                            products.Add(product);
                        }
                    }
                    #endregion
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

            var httpClient = new HttpClient();
            try
            {
                var html = await httpClient.GetStringAsync(url);
                var htmlDocument = new HtmlDocument();
                htmlDocument.LoadHtml(html);

                //var error404 = htmlDocument.DocumentNode.SelectSingleNode("//div[contains(@class, 'not-found-page')]");
                //var unavailableElement1 = htmlDocument.DocumentNode.SelectSingleNode("//button[contains(@class, 'unavailable')]");
                var unavailableElement = htmlDocument.DocumentNode.SelectSingleNode("//button[contains(@id, 'add-to-cart-button-')]");
                if (unavailableElement != null)
                {
                    var main = htmlDocument.DocumentNode.SelectSingleNode("//h1[contains(@class, 'pdp-title-fa')]");
                    if (main != null)
                    {
                        #region Title
                        var titles = GetName(htmlDocument);
                        #endregion

                        #region Category
                        string category = GetCategory(htmlDocument);
                        #endregion

                        var scriptNode = htmlDocument.DocumentNode.SelectSingleNode("//script[contains(text(), 'var combinations')]");
                        if (scriptNode != null)
                        {
                            string scriptContent = scriptNode.InnerText;
                            int startIndex = scriptContent.IndexOf("var combinations = ") + "var combinations = ".Length;
                            int endIndex = scriptContent.IndexOf(";", startIndex);
                            string productInfo = scriptContent.Substring(startIndex, endIndex - startIndex).Trim().UrlCorrection().ToUtf8();
                            List<GooshiShopModel>? productItems = JsonConvert.DeserializeObject<List<GooshiShopModel>>(productInfo);
                            if (productItems != null && productItems.Count > 0)
                            {
                                var productIdElemnt = htmlDocument.DocumentNode.SelectSingleNode("//div[@data-productid]");
                                if (productIdElemnt != null)
                                {
                                    int productId = productIdElemnt.GetAttributeValue("data-productid", 0);
                                    if (productId > 0)
                                    {
                                        #region Brand
                                        string brand = "";
                                        var scriptNodeList = htmlDocument.DocumentNode.SelectNodes("//script[@type='application/ld+json']");
                                        if (scriptNodeList != null)
                                        {
                                            var node = scriptNodeList.FirstOrDefault(x => x.InnerText.Contains("brand"));
                                            if (node != null)
                                            {
                                                string scriptJson = node.InnerText.Trim().UrlCorrection().ToUtf8();
                                                var brandModel = JsonConvert.DeserializeObject<GooshiShopModel_Product>(scriptJson);
                                                if (brandModel != null && brandModel.Brand != null)
                                                {
                                                    brand = brandModel.Brand.Name.Trim();
                                                }
                                            }
                                        }
                                        #endregion

                                        var tasks = new List<Task<GooshiShopColorWarrantyPriceModel?>>();
                                        foreach (var productItem in productItems)
                                        {
                                            tasks.Add(Task.Run(() => GetColorWarrantyPrice(htmlDocument, productId, productItem)));
                                        }
                                        var listData = await Task.WhenAll(tasks);
                                        if (listData != null && listData.Length > 0)
                                        {
                                            foreach (var data in listData)
                                            {
                                                if (data != null)
                                                {
                                                    ProductShopViewModel product = new ProductShopViewModel()
                                                    {
                                                        Name = titles["fa"],
                                                        EnName = titles["en"],
                                                        Category = category,
                                                        Brand = brand,
                                                        Color = data.Color,
                                                        Seller = this.Name,
                                                        DeliveryType = "اکسپرس",
                                                        Warranty = data.Warranty,
                                                        Price = data.Price,
                                                        PriceWithDiscount = data.PriceWithDiscount,
                                                        PriceDiscountPercent = data.DiscountPercent,
                                                        PriceUnit = data.PriceUnit,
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
            finally
            {
                httpClient.Dispose();
            }

            return products;
        }
        #endregion

        #region Selenium Get Data Methods
        private List<ProductWarrantyViewModel> GetWarrantyPriceListSelenium(ChromeDriver driver)
        {
            List<ProductWarrantyViewModel> warrantyList = new();
            try
            {
                try
                {
                    var warrantyElement = driver.FindElement(By.ClassName("pdp-Warranty-fixed-title"));
                    var warranty = warrantyElement.Text.Trim();

                    ProductWarrantyViewModel model = new()
                    {
                        Warranty = warranty,
                        Price = GetPriceSelenium(driver)
                    };
                    warrantyList.Add(model);
                    return warrantyList;
                }
                catch { }

                try
                {
                    var warrantyElements = driver.FindElements(By.XPath("//ul[contains(@class, 'warranty-desktop')]/li/label"));
                    foreach (var warrantyElement in warrantyElements)
                    {
                        IJavaScriptExecutor executor = (IJavaScriptExecutor)driver;
                        executor.ExecuteScript("arguments[0].click();", warrantyElement);

                        System.Threading.Thread.Sleep(500);
                        var warranty = warrantyElement.Text.Trim();
                        if (!string.IsNullOrEmpty(warranty))
                        {
                            ProductWarrantyViewModel model = new()
                            {
                                Warranty = warrantyElement.Text.Trim(),
                                Price = GetPriceSelenium(driver)
                            };
                            warrantyList.Add(model);
                        }
                    }
                }
                catch { }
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
            return warrantyList;
        }

        private ProductPriceViewModel? GetPriceSelenium(ChromeDriver driver)
        {
            ProductPriceViewModel priceList = new();
            try
            {
                try
                {
                    //var priceElement = driver.FindElement(By.XPath("//div[@class='pdp-price-box']/div/div/span/span[@class='special-number-old']"));
                    var priceElement = driver.FindElement(By.XPath("//div[@class='pdp-price-box']//span[@class='special-number-old']"));
                    var p = priceElement.Text.Replace("تومان", "").Replace("٬", "").Replace(",", "").Trim();
                    priceList.Price = long.Parse(p);

                    var priceWithDiscountElement = driver.FindElement(By.XPath("//div[@class='pdp-price-box']/div/div/div/span[@class='price actual-price']"));
                    var pWithDiscount = priceWithDiscountElement.Text.Replace("تومان", "").Replace("٬", "").Replace(",", "").Trim();
                    priceList.PriceWithDiscount = long.Parse(pWithDiscount);

                    var priceDiscountPercentElement = driver.FindElement(By.XPath("//div[@class='pdp-price-box']//span[@class='special-number']"));
                    var priceDiscountPercent = priceDiscountPercentElement.Text.Replace('%', ' ').Trim();
                    priceList.PriceDiscountPercent = int.Parse(priceDiscountPercent);
                }
                catch
                {
                    var priceElement = driver.FindElement(By.XPath("//div[@class='pdp-price-box']/div/div/div/span[@class='price actual-price']"));
                    var p = priceElement.Text.Replace("تومان", "").Replace("٬", "").Replace(",", "").Trim();
                    priceList.Price = long.Parse(p);
                }

                priceList.PriceUnit = "تومان";
            }
            catch (Exception ex)
            {
                var msg = ex.Message;
                if (ex.InnerException != null && !string.IsNullOrEmpty(ex.InnerException.Message))
                {
                    msg += ", Inner: " + ex.InnerException.Message;
                }
                Serilog.Log.Error($"{GetThis()}: {msg}");
                return null;
            }
            return priceList;
        }
        #endregion

        #region HtmlAgilityPack Get Data Methods
        private Dictionary<string, string> GetName(HtmlDocument htmlDocument)
        {
            Dictionary<string, string> result = new Dictionary<string, string>();
            try
            {
                var titleFa = htmlDocument.DocumentNode.SelectSingleNode("//h1[contains(@class, 'pdp-title-fa')]");
                if (titleFa != null)
                {
                    result.Add("fa", titleFa.InnerText.Trim());
                }
                else
                {
                    result.Add("fa", "");
                }
                var titleEn = htmlDocument.DocumentNode.SelectSingleNode("//h2[contains(@class, 'pdp-title-en')]");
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
                var categoryElements = htmlDocument.DocumentNode.SelectNodes("//li[@itemprop='itemListElement']");
                result = categoryElements.Skip(1).First().InnerText.Replace("/", "").Replace("\r\n", "").Trim();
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

        private async Task<GooshiShopColorWarrantyPriceModel?> GetColorWarrantyPrice(HtmlDocument htmlDocument, int productId, GooshiShopModel model)
        {
            GooshiShopColorWarrantyPriceModel? result = null;
            string url = $"https://gooshishop.com/plugins/shoppingcart/productdetails_attributechange?productId={productId}";

            try
            {
                #region color
                var xPath = $"//li[@data-attr-value='{model.ColorValue}']//span[contains(@class, 'color-name-attribute')]";
                var colorElement = htmlDocument.DocumentNode.SelectSingleNode($"//li[@data-attr-value='{model.ColorValue}']//span[contains(@class, 'color-name-attribute')]");
                if (colorElement == null)
                {
                    return null;
                }
                string color = colorElement.InnerText.Trim();
                #endregion

                #region Warranty
                var warrantyElement = htmlDocument.DocumentNode.SelectSingleNode($"//div[@id='product_attribute_input_{model.WarrantyId}']");
                string warranty = "";
                if (warrantyElement != null)
                {
                    warranty = warrantyElement.InnerText.Trim();
                }
                #endregion

                using HttpClient client = new HttpClient();
                //client.DefaultRequestHeaders.Add("Content-Type", "application/x-www-form-urlencoded");
                var formData = new FormUrlEncodedContent(new[]
                {
                    new KeyValuePair<string, string>($"product_attribute_{model.ColorId}", model.ColorValue.ToString()),
                    new KeyValuePair<string, string>($"product_attribute_{model.WarrantyId}", model.WarrantyValue.ToString())
                });
                HttpResponseMessage response = await client.PostAsync(url, formData);
                response.EnsureSuccessStatusCode();
                string responseBody = await response.Content.ReadAsStringAsync();
                client.Dispose();
                var options = new JsonSerializerOptions
                {
                    PropertyNameCaseInsensitive = true
                };
                var responseResult = System.Text.Json.JsonSerializer.Deserialize<GooshiShopModel_Response>(responseBody, options);

                //var responseResult2 = JsonConvert.DeserializeObject<GooshiShopModel_Response>(responseBody);

                if (responseResult == null)
                {
                    return null;
                }

                if (responseResult.StockAvailabilityType.ToLower() == "outofstock") 
                {
                    return null;
                }

                #region Price
                string productPriceUnit = "تومان";
                long productPrice = (long)responseResult.PriceWithoutDiscountValue;
                int productPriceDiscountPercent = responseResult.DiscountPercentage.IsNullOrEmpty() ? 0 : int.Parse(responseResult.DiscountPercentage.Replace("%", ""));
                long productPriceWithDiscount = (productPriceDiscountPercent > 0) ? (long)responseResult.PriceValue : 0;
                #endregion

                result = new GooshiShopColorWarrantyPriceModel 
                { 
                    Color = color,
                    Warranty = warranty,
                    DiscountPercent = productPriceDiscountPercent,
                    PriceUnit = productPriceUnit,
                    Price = productPrice,
                    PriceWithDiscount = productPriceWithDiscount
                };
            }
            catch (HttpRequestException ex)
            {
                var msg = $"Request error: {ex.Message}";
                if (ex.InnerException != null && !string.IsNullOrEmpty(ex.InnerException.Message))
                {
                    msg += ", Inner: " + ex.InnerException.Message;
                }
                Serilog.Log.Error($"{GetThis()}: {msg}");
            }
            catch (System.Text.Json.JsonException ex)
            {
                var msg = $"JSON parse error: {ex.Message}";
                if (ex.InnerException != null && !string.IsNullOrEmpty(ex.InnerException.Message))
                {
                    msg += ", Inner: " + ex.InnerException.Message;
                }
                Serilog.Log.Error($"{GetThis()}: {msg}");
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
