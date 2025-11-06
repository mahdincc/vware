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
using System.Text.RegularExpressions;

namespace Crawler.Providers
{
    public class SanaHamrahProvider : BaseProvider, IShopFactory
    {
        #region Fields and Variables
        public string Name => "سانا همراه";

        public ConsoleColor Color => ConsoleColor.DarkRed;

        public string BaseUrl => "https://www.sanahamrah.com/";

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

                    var avElement = htmlDocument.DocumentNode.SelectSingleNode("//div[@class='product-price']/span");
                    if (avElement != null)
                    {
                        var checkText = avElement.InnerText.Trim().Replace("تومان", "").Trim();
                        if (checkText.Length == 0)
                        {
                            break;
                        }
                    }

                    string productId = "";
                    var productIdElement = htmlDocument.DocumentNode.SelectSingleNode("//div[@id='product-ribbon-info']");

                    if (productIdElement != null)
                    {
                        productId = productIdElement.GetAttributeValue("data-productid", string.Empty);
                    }

                    var scriptNode = htmlDocument.DocumentNode.SelectSingleNode("//script[contains(text(), '$(document).ready(function(){showHideRadioQuantity(')]");
                    if (scriptNode != null && productId != "")
                    {
                        string scriptText = scriptNode.InnerText;
                        Match match = Regex.Match(scriptText, @"showHideRadioQuantity\(""([^""]+)""\)");
                        if (match.Success)
                        {
                            string productAttributeId = match.Groups[1].Value.Replace("product_attribute_", "");

                            var dtNode = htmlDocument.DocumentNode.SelectSingleNode($"//dt[@id='product_attribute_label_{productAttributeId}']");
                            if (dtNode != null)
                            {
                                var labelNodes = htmlDocument.DocumentNode.SelectNodes($"//dd[@id='product_attribute_input_{productAttributeId}']//li/label");

                                if (labelNodes != null)
                                {
                                    Dictionary<string, string> colorsDic = new();
                                    foreach (var label in labelNodes)
                                    {
                                        string productAttributeValue = label.GetAttributeValue("for", string.Empty);
                                        if (!string.IsNullOrEmpty(productAttributeValue))
                                        {
                                            productAttributeValue = productAttributeValue.Replace($"product_attribute_{productAttributeId}_", "");
                                            string colorName = label.InnerText.Trim();
                                            colorsDic.Add(productAttributeValue, colorName);
                                        }
                                    }

                                    if (colorsDic.Count > 0)
                                    {
                                        #region Title & Warranty
                                        string warranty = "";

                                        string titleFa = "";
                                        var productFaNameElement = htmlDocument.DocumentNode.SelectSingleNode("//div[@class='product-name']/h1");
                                        if (productFaNameElement != null)
                                        {
                                            titleFa = productFaNameElement.InnerText.Trim();
                                        }

                                        string titleEn = "";
                                        var productEnNameElement = htmlDocument.DocumentNode.SelectSingleNode("//div[@class='short-description']");
                                        if (productEnNameElement != null)
                                        {
                                            var description = productEnNameElement.InnerText.Trim().Split(") ");
                                            warranty = description[0].Replace("(", "").Trim();
                                            titleEn = description[1].Trim();
                                        }

                                        Dictionary<string, string> titles = new()
                                        {
                                            { "fa", titleFa },
                                            { "en", titleEn }
                                        };
                                        #endregion

                                        #region Category
                                        string category = "";
                                        var categoryElement = htmlDocument.DocumentNode.SelectSingleNode("//li[@itemprop='itemListElement']/a/span[@itemprop='name']");
                                        if (categoryElement != null)
                                        {
                                            category = categoryElement.InnerText.Trim();
                                        }
                                        #endregion

                                        #region Brand
                                        string brand = "";
                                        #endregion

                                        foreach (KeyValuePair<string, string> entry in colorsDic)
                                        {
                                            long price = await CallApiAsync(url, productId, productAttributeId, entry.Key);
                                            if (price > 0) 
                                            {
                                                #region color
                                                string color = entry.Value;
                                                #endregion

                                                #region Price
                                                string productPriceUnit = "تومان";
                                                long productPrice = price;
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

        private async Task<long> CallApiAsync(string url, string productId, string productAttributeId, string productAttributeValue)
        {
            long result = 0;
            using HttpClient client = new HttpClient();
            try
            {
                string apiUrl = $"https://www.sanahamrah.com/shoppingcart/productdetails_attributechange?productId={productId}";
                var request = new HttpRequestMessage(HttpMethod.Post, apiUrl);
                var content = new MultipartFormDataContent();
                //content.Add(new StringContent("121"), "product_attribute_38");
                content.Add(new StringContent(productAttributeValue), $"product_attribute_{productAttributeId}");
                request.Content = content;
                var response = await client.SendAsync(request);
                response.EnsureSuccessStatusCode();
                var responseBody = await response.Content.ReadAsStringAsync();
                var model = JsonConvert.DeserializeObject<SanaHamrahModel>(responseBody);
                if (model != null) 
                {
                    string price = model.Price.Replace("تومان", "").Replace(",", "").Trim();
                    if (!price.IsNullOrEmpty()) 
                    {
                        long.TryParse(price, out result);
                    }
                }
            }
            catch (HttpRequestException ex)
            {
                var msg = $"URL: {url} - Error: {ex.Message}";

                if (ex.InnerException != null && !string.IsNullOrEmpty(ex.InnerException.Message))
                {
                    msg += ", Inner: " + ex.InnerException.Message;
                }
                Serilog.Log.Error($"{GetThis()}: {msg}");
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
            return result;
        }
        #endregion
    }
}
