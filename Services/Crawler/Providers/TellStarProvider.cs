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
    public class TellStarProvider : BaseProvider, IShopFactory
    {
        #region Fields and Variables
        public string Name => "تل استار";

        public ConsoleColor Color => ConsoleColor.DarkBlue;

        public string BaseUrl => "https://tellstar.ir/";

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

                var productInfoElement = htmlDocument.DocumentNode.SelectSingleNode("//div[contains(@x-data, 'product(')]");

                if (productInfoElement != null) 
                {
                    var productInfo = productInfoElement.GetAttributeValue("x-data", string.Empty);
                    string pattern = @"product\s*\((.*)\)";
                    var match = Regex.Match(productInfo.ToString(), pattern, RegexOptions.Singleline);
                    if (match.Success)
                    {
                        #region Title
                        string titleFa = "";
                        string titleEn = "";
                        var titleElemnt = htmlDocument.DocumentNode.SelectSingleNode("//div[@class='product-meta-title']/div/h5");
                        if (titleElemnt != null)
                        {
                            titleFa = titleElemnt.InnerText.Trim();
                            if (!titleFa.IsNullOrEmpty())
                            {
                                if (titleFa.Contains("-"))
                                {
                                    var titleList = titleFa.Split('-');
                                    titleFa = titleList[1].ToString().Trim();
                                    titleEn = titleList[0].ToString().Trim();
                                }
                                else if (titleFa.Contains("_")) 
                                {
                                    var titleList = titleFa.Split('_');
                                    titleFa = titleList[1].ToString().Trim();
                                    titleEn = titleList[0].ToString().Trim();
                                }
                            }
                        }
                        if(titleEn.IsNullOrEmpty())
                        {
                            titleEn = titleFa;
                        }
                        Dictionary<string, string> titles = new()
                        {
                            { "fa", titleFa.Replace("&quot;" , "\"") },
                            { "en", titleEn.Replace("&quot;" , "\"") }
                        };
                        #endregion

                        #region Category
                        string category = "";
                        #endregion

                        var data = htmlDocument.DocumentNode.SelectNodes("//div[@class='product-meta-color-items']/label");
                        Dictionary<(string Id, int Value), string> colorWarrantyData = new();
                        foreach (var item in data)
                        {
                            var ids = item.GetAttributeValue("for", string.Empty);
                            var idList = ids.Split("-");
                            var attributeId = idList[1].ToString();
                            var attributeValue = int.Parse(idList[2].ToString());
                            var text = item.InnerText.Replace("\n", "").Trim();

                            colorWarrantyData.Add((attributeId, attributeValue), text);
                        }

                        string content = match.Groups[1].Value;
                        var results = SplitData(content);
                        var jsonContent = results[0].Replace("&quot;", "\"").Trim();
                        TellStarModel productItems = JsonConvert.DeserializeObject<TellStarModel>(jsonContent);

                        //var isInStockItems = productItems.Values.All(item => item.InStock);
                        var inStockProductItems = productItems.Values.Where(item => item.InStock).ToList();
                        
                        foreach (var productItem in inStockProductItems)
                        {
                            #region color
                            colorWarrantyData.TryGetValue(("71", productItem.AttributeValues.ColorId), value: out var color);
                            #endregion

                            #region Warranty
                            colorWarrantyData.TryGetValue(("70", productItem.AttributeValues.WarrantyId), value: out var warranty);
                            #endregion

                            #region Price
                            string productPriceUnit = "تومان";
                            long productPrice = productItem.Price;
                            long productPriceWithDiscount = productItem.OffPrice;
                            int productPriceDiscountPercent = productItem.OffPercent;
                            #endregion

                            ProductShopViewModel product = new ProductShopViewModel()
                            {
                                Name = titles["fa"],
                                EnName = titles["en"],
                                Category = category,
                                Color = color ?? "",
                                Seller = this.Name,
                                DeliveryType = "اکسپرس",
                                Warranty = warranty ?? "",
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

        private List<string> SplitData(string input)
        {
            var results = new List<string>();
            int braceCount = 0;
            int startIndex = 0;

            for (int i = 0; i < input.Length; i++)
            {
                if (input[i] == '{')
                    braceCount++;
                else if (input[i] == '}')
                    braceCount--;

                // Split on commas outside of braces
                if (input[i] == ',' && braceCount == 0)
                {
                    results.Add(input.Substring(startIndex, i - startIndex).Trim());
                    startIndex = i + 1;
                }
            }

            // Add the last part
            if (startIndex < input.Length)
            {
                results.Add(input.Substring(startIndex).Trim());
            }

            return results;
        }
    }
}
