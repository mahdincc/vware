using Crawler.Base;
using Crawler.Interfaces;
using Domains.Enums;
using Domains.ViewModels;
using Domains.Models.Crawler;
using Crawler.Models.Domains;
using GiliX.Common;
using HtmlAgilityPack;
using OpenQA.Selenium;
using static OpenQA.Selenium.BiDi.Modules.BrowsingContext.Locator;
using Crawler.Models.Shops;
using FluentResults;
using Newtonsoft.Json;
using OpenQA.Selenium.BiDi.Modules.Log;

namespace Crawler.Providers
{
    public class KalamikProvider : BaseProvider, IShopFactory
    {
        #region Fields and Variables
        public string Name => "کالامیک";

        public ConsoleColor Color => ConsoleColor.DarkYellow;

        public string BaseUrl => "https://www.kalamik.com/";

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
                var httpClient = new HttpClient();

                try
                {
                    var html = await httpClient.GetStringAsync(url);
                    var htmlDocument = new HtmlDocument();
                    htmlDocument.LoadHtml(html);

                    find = true;

                    var error404Element = htmlDocument.DocumentNode.SelectSingleNode("//img[@src='error404.png']");

                    if (error404Element == null)
                    {
                        var unavailableElement = htmlDocument.DocumentNode.SelectSingleNode("//div[@class='product-price-load-show']/a[@class='btn']/span[@class='currency']");
                        if (unavailableElement != null)
                        {
                            var txt = unavailableElement.InnerText.Trim();
                            if (txt == "ناموجود")
                            {
                                return products;
                            }
                        }

                        //
                        #region Title
                        string titleFa = "";
                        var titelFaElement = htmlDocument.DocumentNode.SelectSingleNode("//div[@class='productPageSingle']/span[contains(@class, 'innerPageTitle')]");
                        if (titelFaElement != null)
                        {
                            titleFa = titelFaElement.InnerText.Replace("&zwnj;", "").Trim();
                        }

                        string titleEn = "";
                        var titelEnElement = htmlDocument.DocumentNode.SelectSingleNode("//div[@class='productPageSingle']/h2[contains(@class, 'innerPageSubTitle')]");
                        if (titelEnElement != null)
                        {
                            titleEn = titelEnElement.InnerText.Trim();
                        }

                        Dictionary<string, string> titles = new()
                        {
                            { "fa", titleFa },
                            { "en", titleEn }
                        };
                        #endregion

                        #region Category
                        string category = "";
                        var categoryElement = htmlDocument.DocumentNode.SelectSingleNode("//div[@class='productPageSingle']/div[@class='productPage__data']/div[@class='productPage__data--cat']/a");
                        if (categoryElement != null)
                        {
                            category = categoryElement.InnerText.Trim();
                        }
                        #endregion

                        #region Brand
                        string brand = "";
                        var brandElement = htmlDocument.DocumentNode.SelectSingleNode("//li[div[@class='stl_r' and text()='برند']]");
                        if (brandElement != null)
                        {
                            var brandDivElement = brandElement.SelectSingleNode(".//div[@class='stl_l']");
                            if (brandDivElement != null)
                            {
                                brand = brandDivElement.InnerText.Trim();
                            }
                        }
                        #endregion

                        var colorElements = htmlDocument.DocumentNode.SelectNodes("//label[contains(@class, 'colorBox__label')]//input[@type='radio']");
                        if (colorElements != null)
                        {
                            foreach (var colorClement in colorElements)
                            {
                                string color = colorClement.GetAttributeValue("data-title", string.Empty);
                                string colorId = colorClement.GetAttributeValue("data-val", string.Empty);

                                //Console.WriteLine($"Color: {dataTitle}, Value: {dataVal}");

                                #region Warranty & Price
                                var infoData = await CallApiAsync(url, colorId);


                                if (infoData.Price > 0) 
                                {
                                    #region Warranty
                                    string warranty = infoData.Warranty;
                                    #endregion

                                    #region Price
                                    string productPriceUnit = "تومان";
                                    long productPrice = infoData.Price;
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
                                #endregion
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

        private async Task<KalamikModel> CallApiAsync(string url, string colorId)
        {
            KalamikModel result = new KalamikModel
            {
                Price = 0,
                Warranty = ""
            };
            using HttpClient client = new HttpClient();
            try
            {
                string apiUrl = $"{url}?attributesid=0&colorid={colorId}&ajax=ok&action=price_show";
                var request = new HttpRequestMessage(HttpMethod.Get, apiUrl);
                var response = await client.SendAsync(request);
                response.EnsureSuccessStatusCode();
                var responseBody = await response.Content.ReadAsStringAsync();

                var htmlDocument = new HtmlDocument();
                htmlDocument.LoadHtml(responseBody);
                //Warranty & Price
                var warrantyElement = htmlDocument.DocumentNode.SelectSingleNode("//div[@class='product-price-load-show']/div[@class='productPage__item--select']/select[@id='attr']/option");
                if (warrantyElement != null)
                {
                    result.Warranty = warrantyElement.InnerText.Trim();
                }

                var priceElement = htmlDocument.DocumentNode.SelectSingleNode("//div[@class='product-price-load-show']/div[@class='productPage__item__price']/span[@class='productPage__item__price--new']/span");
                if (priceElement != null)
                {
                    string strPrice = priceElement.InnerText.Replace(",", "").Trim().PersianToEnglish();
                    if (!strPrice.IsNullOrEmpty())
                    {
                        long price = 0;
                        long.TryParse(strPrice, out price);
                        result.Price = price;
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
