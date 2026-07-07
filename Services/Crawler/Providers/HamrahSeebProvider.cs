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
using System.Text.RegularExpressions;
using System.Threading;

namespace Crawler.Providers
{
    public class HamrahSeebProvider : BaseProvider, IShopFactory, ICancellableShopFactory
    {
        #region Fields and Variables
        public string Name => "همراه سیب درخشان";

        public ConsoleColor Color => ConsoleColor.Blue;

        public string BaseUrl => "https://hamrahseeb.net/";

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

                    var productAvailabilityElement = htmlDocument.DocumentNode.SelectSingleNode("//meta[@property='product:availability']");
                    if (productAvailabilityElement != null)
                    {
                        string productAvailabe = productAvailabilityElement.GetAttributeValue("content", string.Empty);
                        if (!productAvailabe.IsNullOrEmpty() && productAvailabe.ToLower() == "instock")
                        {
                            #region Title
                            string titleFa = "";
                            string titleEn = "";
                            var titleElement = htmlDocument.DocumentNode.SelectSingleNode("//span[@class='breadcrumb-last']");
                            if (titleElement != null)
                            {
                                titleFa = titleElement.InnerText.Replace("\n", "").Replace("\t", "").Trim();
                            }
                            Dictionary<string, string> titles = new()
                                    {
                                        { "fa", titleFa },
                                        { "en", titleEn }
                                    };
                            #endregion

                            #region Category
                            var breadcrumbElements = htmlDocument.DocumentNode.SelectNodes("//nav[@class='woocommerce-breadcrumb']/a");
                            string category = breadcrumbElements.Skip(1).First().InnerText.Replace("\n", "").Replace("\t", "").Trim();
                            #endregion

                            #region Brand
                            string brand = "";
                            var scriptNode = htmlDocument.DocumentNode.SelectSingleNode("//script[@type='application/ld+json' and contains(text(), 'brand')]");
                            if (scriptNode != null)
                            {
                                string jsonContent = scriptNode.InnerText;
                                var jsonObject = JObject.Parse(jsonContent);

                                if (jsonObject != null)
                                {
                                    if (jsonObject != null && jsonObject["brand"] != null && jsonObject["brand"]["name"] != null)
                                    {
                                        brand = jsonObject["brand"]["name"].ToString();
                                    }
                                }
                            }
                            #endregion

                            #region Warranty
                            string warranty = "گارانتی شرکتی";
                            #endregion

                            #region color
                            string color = "";
                            #endregion

                            #region Price
                            string productPriceUnit = "تومان";
                            long productPrice = 0;
                            long productPriceWithDiscount = 0;
                            int productPriceDiscountPercent = 0;
                            #endregion

                            var productInfoElement = htmlDocument.DocumentNode.SelectSingleNode("//form[contains(@class, 'variations_form')]");
                            if (productInfoElement != null)
                            {
                                string? productInfo = productInfoElement.GetAttributeValue("data-product_variations", string.Empty);
                                if (!productInfo.IsNullOrEmpty())
                                {
                                    productInfo = productInfo.UrlCorrection().ToUtf8().Replace("&quot;", "\"");
                                    List<HamrahSeebModel> productItems = JsonConvert.DeserializeObject<List<HamrahSeebModel>>(productInfo);

                                    if (productItems != null && productItems.Count > 0)
                                    {
                                        bool isNotInStock = productItems.All(product => product.IsInStock == false);
                                        if (!isNotInStock)
                                        {
                                            #region Color List
                                            Dictionary<string, string> colorDictionary = new();
                                            HtmlNodeCollection colorElements = htmlDocument.DocumentNode.SelectNodes("//select[@id='pa_color']/option");
                                            if (colorElements != null && colorElements.Count > 0)
                                            {
                                                foreach (var colorElement in colorElements)
                                                {
                                                    string enColor = colorElement.GetAttributeValue("value", string.Empty).Trim().UrlCorrection().ToUtf8();
                                                    if (!enColor.IsNullOrEmpty())
                                                    {
                                                        string faColor = colorElement.InnerText.Trim().UrlCorrection().ToUtf8();
                                                        colorDictionary.Add(enColor, faColor);
                                                    }
                                                }
                                            }
                                            #endregion

                                            var inStockProductList = productItems.Where(product => product.IsInStock).ToList();
                                            foreach (var inStockProduct in inStockProductList)
                                            {
                                                #region color
                                                if (inStockProduct.Attributes.Color != null)
                                                {
                                                    color = inStockProduct.Attributes.Color.Trim();
                                                    if (!color.IsNullOrEmpty() && colorDictionary.Count > 0)
                                                    {
                                                        if (colorDictionary.ContainsKey(color))
                                                        {
                                                            color = colorDictionary[color];
                                                        }
                                                    }
                                                }
                                                if (color.IsNullOrEmpty())
                                                {
                                                    color = "بدون رنگ";
                                                }
                                                #endregion

                                                #region Price
                                                productPrice = inStockProduct.DisplayRegularPrice;
                                                productPriceWithDiscount = inStockProduct.DisplayPrice;
                                                productPriceDiscountPercent = ToolsHelper.GetPercentage(productPrice, productPriceWithDiscount);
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
                                #region color
                                color = "بدون رنگ";
                                #endregion

                                #region Price
                                var productPriceAmountElement = htmlDocument.DocumentNode.SelectSingleNode("//meta[@property='product:price:amount']");
                                if (productPriceAmountElement != null)
                                {
                                    string productPriceAmount = productPriceAmountElement.GetAttributeValue("content", string.Empty);
                                    productPrice = long.Parse(productPriceAmount);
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
                catch (OperationCanceledException)
                {
                    throw;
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
                catch (Exception ex)
                {
                    LogProviderError(Name, url, ex);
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
    }
}
