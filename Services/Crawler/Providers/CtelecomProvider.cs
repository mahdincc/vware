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
using OpenQA.Selenium;
using OpenQA.Selenium.Chrome;
using System.Text.Json;

namespace Crawler.Providers
{
    public class CtelecomProvider : BaseProvider, IShopFactory
    {
        #region Fields and Variables
        public string Name => "سی تلکام";

        public ConsoleColor Color => ConsoleColor.DarkGray;

        public string BaseUrl => "https://shop.ctelecom.ir/";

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
                ByMain = By.XPath("//div[@class='km-product-title']"),
                ByUnavailable = By.XPath("//div[contains(@class, 'km-no-quantity')]"),
                ByError404 = By.XPath("//i[@class='fal fa-warning']")
            };
            var driver = await InitializeCrawler(url, options, locators);
            if (driver == null)
            {
                return products;
            }
            try
            {
                var inputElement = driver.FindElement(By.XPath("//input[@name='product_id']"));
                string productId = inputElement.GetAttribute("value");
                CtelecomModel model = new CtelecomModel
                {
                    ProductId = productId
                };

                #region Title
                var titles = GetNameSelenium(driver);
                #endregion

                #region Category
                string category = GetCategorySelenium(driver);
                #endregion

                #region Warranty
                var WarrantyElement = driver.FindElement(By.XPath("//span[contains(@class, 'km-warranty-special-text')]"));
                model.WarrantyId = WarrantyElement.GetAttribute("km-id");
                model.AttributeWarrantyId = WarrantyElement.GetAttribute("km-group-id");
                string warranty = WarrantyElement.Text.Trim().PersianToEnglish();
                #endregion

                IWebElement colorSelectElement = driver.FindElement(By.XPath("//select[contains(@id, 'product_attribute_')]"));
                model.AttributeColorId = colorSelectElement.GetAttribute("id").Replace("product_attribute_", "");
                IReadOnlyCollection<IWebElement> colorElements = colorSelectElement.FindElements(By.XPath("./option"));
                foreach (var colorElement in colorElements)
                {
                    #region color
                    string color = colorElement.Text.Trim();
                    #endregion

                    model.ColorId = colorElement.GetAttribute("value");

                    var priceModel = await GetPrice(model);
                    if (priceModel != null && !priceModel.Price.IsNullOrEmpty())
                    {
                        #region Price
                        string productPriceUnit = "تومان";
                        long productPrice = 0;
                        int productPriceDiscountPercent = 0;
                        long productPriceWithDiscount = 0;

                        if (priceModel.OldPrice.IsNullOrEmpty())
                        {
                            productPrice = long.Parse(priceModel.Price.Replace(productPriceUnit, "").Replace(",", "").Trim());
                        }
                        else
                        {
                            productPrice = long.Parse(priceModel.OldPrice.Replace(productPriceUnit, "").Replace(",", "").Trim());
                            productPriceWithDiscount = long.Parse(priceModel.Price.Replace(productPriceUnit, "").Replace(",", "").Trim());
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
                //var error404 = htmlDocument.DocumentNode.SelectSingleNode("//i[@class='fal fa-warning']");
                var unavailableElement = htmlDocument.DocumentNode.SelectSingleNode("//div[contains(@class, 'km-no-quantity')]");
                if (unavailableElement == null)
                {
                    var main = htmlDocument.DocumentNode.SelectSingleNode("//div[@class='km-product-title']");
                    if (main != null)
                    {
                        var inputElement = htmlDocument.DocumentNode.SelectSingleNode("//input[@name='product_id']");
                        string productId = inputElement.GetAttributeValue("value", string.Empty);
                        CtelecomModel model = new CtelecomModel
                        {
                            ProductId = productId
                        };

                        #region Title
                        var titles = GetName(htmlDocument);
                        #endregion

                        #region Category
                        string category = GetCategory(htmlDocument);
                        #endregion

                        #region Warranty
                        var WarrantyElement = htmlDocument.DocumentNode.SelectSingleNode("//span[contains(@class, 'km-warranty-special-text')]");
                        model.WarrantyId = WarrantyElement.GetAttributeValue("km-id", string.Empty);
                        model.AttributeWarrantyId = WarrantyElement.GetAttributeValue("km-group-id", string.Empty);
                        string warranty = WarrantyElement.InnerText.Trim().PersianToEnglish();
                        #endregion

                        #region Brand
                        string brand = "";
                        var BrandElement = htmlDocument.DocumentNode.SelectSingleNode("//div[@itemprop='brand']/a/span[@itemprop='name']");
                        if (BrandElement != null)
                        {
                            brand = BrandElement.InnerText.Trim();
                        }
                        #endregion

                        var colorSelectElement = htmlDocument.DocumentNode.SelectSingleNode("//select[contains(@id, 'product_attribute_')]");
                        model.AttributeColorId = colorSelectElement.GetAttributeValue("id", string.Empty).Replace("product_attribute_", "");
                        var colorElements = colorSelectElement.SelectNodes("./option");
                        foreach (var colorElement in colorElements)
                        {
                            #region color
                            string color = colorElement.InnerText.Trim();
                            #endregion

                            model.ColorId = colorElement.GetAttributeValue("value", string.Empty);

                            var priceModel = await GetPrice(model);
                            if (priceModel != null && !priceModel.Price.IsNullOrEmpty())
                            {
                                #region Price
                                string productPriceUnit = "تومان";
                                long productPrice = 0;
                                int productPriceDiscountPercent = 0;
                                long productPriceWithDiscount = 0;

                                if (priceModel.OldPrice.IsNullOrEmpty())
                                {
                                    productPrice = long.Parse(priceModel.Price.Replace(productPriceUnit, "").Replace(",", "").Trim());
                                }
                                else
                                {
                                    productPrice = long.Parse(priceModel.OldPrice.Replace(productPriceUnit, "").Replace(",", "").Trim());
                                    productPriceWithDiscount = long.Parse(priceModel.Price.Replace(productPriceUnit, "").Replace(",", "").Trim());
                                    productPriceDiscountPercent = ToolsHelper.GetPercentage(productPrice, productPriceWithDiscount);
                                }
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
                httpClient.Dispose();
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
                var titleFa = driver.FindElement(By.XPath("//div[@class='km-product-title']/h1[@class='km-title']"));
                result.Add("fa", titleFa.Text.Trim());
                try
                {
                    var titleEn = driver.FindElement(By.XPath("//div[@class='km-product-title']/h2[@class='km-title-en']"));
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
                IReadOnlyCollection<IWebElement> categoryElements = driver.FindElements(By.XPath("//section[@class='km-breadcrumb']/ul/li"));
                result = categoryElements.Skip(1).First().Text.Trim();
                if (result == "محصولات")
                {
                    result = categoryElements.Skip(2).First().Text.Trim();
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

        private async Task<CtelecomModel_Response?> GetPrice(CtelecomModel model)
        {
            string url = $"https://shop.ctelecom.ir/shoppingcart/productdetails_attributechange?productId={model.ProductId}";
            try
            {
                using HttpClient client = new HttpClient();
                //client.DefaultRequestHeaders.Add("Content-Type", "application/x-www-form-urlencoded");
                var formData = new FormUrlEncodedContent(new[]
                {
                    new KeyValuePair<string, string>("product_id", model.ProductId),
                    new KeyValuePair<string, string>($"product_attribute_{model.AttributeWarrantyId}", model.WarrantyId),
                    new KeyValuePair<string, string>($"product_attribute_{model.AttributeColorId}", model.ColorId)
                });

                HttpResponseMessage response = await client.PostAsync(url, formData);
                response.EnsureSuccessStatusCode();
                string responseBody = await response.Content.ReadAsStringAsync();
                client.Dispose();
                var options = new JsonSerializerOptions
                {
                    PropertyNameCaseInsensitive = true
                };
                return JsonSerializer.Deserialize<CtelecomModel_Response>(responseBody, options);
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
            catch (JsonException ex)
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

            return null;
        }
        #endregion

        #region HtmlAgilityPack Get Data Methods
        private Dictionary<string, string> GetName(HtmlDocument htmlDocument)
        {
            Dictionary<string, string> result = new Dictionary<string, string>();
            try
            {
                var titleFa = htmlDocument.DocumentNode.SelectSingleNode("//div[@class='km-product-title']/h1[@class='km-title']");
                if (titleFa != null)
                {
                    result.Add("fa", titleFa.InnerText.Trim());
                }
                else
                {
                    result.Add("fa", "");
                }
                var titleEn = htmlDocument.DocumentNode.SelectSingleNode("//div[@class='km-product-title']/h2[@class='km-title-en']");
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
                var categoryElements = htmlDocument.DocumentNode.SelectNodes("//section[@class='km-breadcrumb']/ul/li");
                result = categoryElements.Skip(1).First().InnerText.Trim();
                if (result == "محصولات")
                {
                    result = categoryElements.Skip(2).First().InnerText.Trim();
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
