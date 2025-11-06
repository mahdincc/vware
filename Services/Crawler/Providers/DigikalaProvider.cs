using Crawler.Base;
using Crawler.Interfaces;
using Crawler.Models.Domains;
using Crawler.Models.Shops;
using Domains.Enums;
using Domains.Models.Crawler;
using Domains.ViewModels;
using Domains.ViewModels.TapsiShop;
using Flurl.Http;
using GiliX.Common;
using Newtonsoft.Json;
using OpenQA.Selenium;
using System.Net;
using System.Numerics;
using System.Security.Authentication;

namespace Crawler.Providers
{
    public class DigikalaProvider : BaseProvider, IShopFactory
    {
        #region Fields and Variables
        public string Name => "دیجی‌کالا";

        public ConsoleColor Color => ConsoleColor.DarkRed;

        public string BaseUrl => "https://www.digikala.com/";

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
                case CrawlerMethod.Api:
                    products = await GetDataApiAsync(url, options);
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

        private async Task<List<ProductShopViewModel>> GetDataApiAsync(string url, CrawlerOptions options)
        {
            List<ProductShopViewModel> products = new List<ProductShopViewModel>();

            url = url.UrlCorrection();
            if (!url.Contains(BaseUrl))
            {
                url = BaseUrl + url;
            }

            int cnt = 0;
            bool find = false;

            while (cnt <= options.RepeatCount)
            {
                cnt++;

                var handler = new HttpClientHandler()
                {
                    AllowAutoRedirect = true,
                    UseCookies = true,
                    CookieContainer = new CookieContainer(),
                    SslProtocols = SslProtocols.Tls13 // Enforcing TLS 1.3
                };

                using HttpClient client = new HttpClient(handler);

                try
                {
                    List<string> urlInfo = url.Split("/").ToList();
                    string? productId = urlInfo.FirstOrDefault(q => q.Contains("dkp"));
                    if (productId != null)
                    {
                        productId = productId.Replace("dkp-", "").Trim();
                        string apiUrl = $"https://api.digikala.com/v2/product/{productId}/";

                        // Add headers to match Postman as closely as possible
                        client.DefaultRequestHeaders.Add("User-Agent", "Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/131.0.0.0 Safari/537.36");
                        client.DefaultRequestHeaders.Add("Accept", "application/json");
                        //client.DefaultRequestHeaders.Add("Accept-Encoding", "gzip, deflate, br");
                        client.DefaultRequestHeaders.Add("Accept-Language", "en-US,en;q=0.9");
                        client.DefaultRequestHeaders.Add("Referer", "https://www.digikala.com/");
                        client.DefaultRequestHeaders.Add("Host", "api.digikala.com");

                        var response = await client.GetAsync(apiUrl);
                        response.EnsureSuccessStatusCode();
                        var responseBody = await response.Content.ReadAsStringAsync();
                        if (responseBody != null)
                        {
                            find = true;
                            //responseBody = Regex.Unescape(responseBody.UrlCorrection());
                            var model = JsonConvert.DeserializeObject<DigikalaModel>(responseBody);
                            if (model != null && model.Status == 200)
                            {
                                if (model.Data.Product.Status != "out_of_stock")
                                {
                                    var dkp = model.Data.Product;

                                    #region Title
                                    Dictionary<string, string> titles = new()
                                    {
                                        { "fa", dkp.TitleFa.Trim() },
                                        { "en", dkp.TitleEn.Trim() }
                                    };
                                    #endregion

                                    #region Category
                                    string category = dkp.Category.TitleFa.Trim();
                                    #endregion

                                    #region Brand
                                    string brand = "";
                                    if (dkp.Brand != null)
                                    {
                                        brand = (dkp.Brand.TitleEn.IsNullOrEmpty()) ?
                                                    dkp.Brand.TitleFa.Trim() :
                                                    dkp.Brand.TitleEn.Trim();
                                    }
                                    #endregion

                                    //Dictionary<int, int> inBoxSellers = new();
                                    List<Digikala_Variant> Variants = JsonConvert.DeserializeObject<List<Digikala_Variant>>(dkp.Variants.ToString());
                                    foreach (var colorItem in dkp.Colors)
                                    {
                                        #region Color
                                        string color = colorItem.Title.Trim();
                                        #endregion

                                        var variantList = Variants?.Where(q => q.Color.Id == colorItem.Id).ToList();
                                        if (variantList != null && variantList.Count > 0) 
                                        {
                                            int inBoxSellerId = variantList.OrderByDescending(q => q.Rank).FirstOrDefault().Seller.Id;

                                            foreach (var variant in variantList)
                                            {
                                                #region Warranty
                                                string warranty = variant.Warranty.TitleFa.Trim();
                                                #endregion

                                                #region Seller
                                                string seller = variant.Seller.Title.Trim();
                                                #endregion

                                                #region DeliveryType
                                                string deliveryType = variant.ShipmentMethods.Description.Trim();
                                                #endregion

                                                #region Price
                                                string productPriceUnit = "تومان";
                                                long productPrice = variant.Price.RrpPrice / 10;
                                                long productPriceWithDiscount = variant.Price.SellingPrice / 10;
                                                int productPriceDiscountPercent = variant.Price.DiscountPercent;
                                                #endregion

                                                ProductShopViewModel product = new ProductShopViewModel()
                                                {
                                                    Name = titles["fa"],
                                                    EnName = titles["en"],
                                                    Category = category,
                                                    Brand = brand,
                                                    Color = color,
                                                    Seller = seller,
                                                    DeliveryType = deliveryType,
                                                    Warranty = warranty,
                                                    Price = productPrice,
                                                    PriceWithDiscount = productPriceWithDiscount,
                                                    PriceDiscountPercent = productPriceDiscountPercent,
                                                    PriceUnit = productPriceUnit,
                                                    Link = url,
                                                    IsInBox = (variant.Seller.Id == inBoxSellerId),
                                                };
                                                products.Add(product);
                                            }
                                        }
                                    }
                                }
                            }
                        }
                    }
                    else
                    {
                        find = true;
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
                    client.Dispose();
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
    }
}
