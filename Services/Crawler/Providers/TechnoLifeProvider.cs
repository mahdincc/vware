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

namespace Crawler.Providers
{
    public class TechnoLifeProvider : BaseProvider, IShopFactory
    {
        #region Fields and Variables
        public string Name => "تکنولایف";

        public ConsoleColor Color => ConsoleColor.DarkBlue;

        public string BaseUrl => "https://www.technolife.ir/";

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
                ByMain = By.Id("pdp_name"),
                ByUnavailable = By.XPath("//button[.//p[text()='موجود شد اطلاع بده']]"),
                ByError404 = By.CssSelector("div[class*='not-found-container']")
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
                var category = GetCategorySelenium(driver);
                #endregion

                #region Colors / Seller / Price / Warranty
                var containerElement = driver.FindElement(By.XPath("//div[@class='mb-6 mt-4 flex w-full flex-col']"));
                //var colorElements1 = containerElement.FindElements(By.XPath(".//p[contains(@class, 'select-none')]"));
                var colorElements = containerElement.FindElements(By.XPath(".//div[@class='cursor-pointer']"));

                foreach (IWebElement colorElement in colorElements)
                {
                    IJavaScriptExecutor executor = (IJavaScriptExecutor)driver;
                    executor.ExecuteScript("arguments[0].click();", colorElement);
                    await Task.Delay(500);

                    var productColor = colorElement.Text.Trim();
                    if (string.IsNullOrEmpty(productColor))
                    {
                        //
                        IWebElement newColorElement = containerElement.FindElement(By.XPath(".//p[@class='mr-2.5 text-sm font-semiBold leading-5 text-primary-shade-1 2xl:mr-2']"));
                        productColor = newColorElement.Text.Trim();
                    }

                    // find all Seller
                    var sellerElements = driver.FindElements(By.XPath("//ul[@id='seller-pdp']/li"));
                    if (sellerElements.Count() > 0)
                    {
                        bool isInBox = true;
                        foreach (var sellerElement in sellerElements)
                        {
                            var sellerInfo = sellerElement.Text.Trim();
                            var sellerInfoList = sellerInfo.Split(new string[] { Environment.NewLine }, StringSplitOptions.None);

                            string productPriceUnit = "تومان";
                            long productPrice = 0;
                            int productPriceDiscountPercent = 0;
                            long productPriceWithDiscount = 0;

                            if (sellerInfoList[7].Trim() == productPriceUnit)
                            {
                                productPrice = long.Parse(sellerInfoList[6].Trim().Replace(",", ""));
                            }
                            else
                            {
                                productPriceDiscountPercent = int.Parse(sellerInfoList[6].Trim());
                                productPrice = long.Parse(sellerInfoList[7].Trim().Replace(",", ""));
                                productPriceWithDiscount = long.Parse(sellerInfoList[8].Trim().Replace(",", ""));
                            }
                            ProductShopViewModel product = new ProductShopViewModel()
                            {
                                Name = titles["fa"],
                                EnName = titles["en"],
                                Category = category,
                                Color = productColor,
                                Seller = sellerInfoList[0].Trim(),
                                DeliveryType = sellerInfoList[3].Trim(),
                                Warranty = sellerInfoList[5].Trim(),
                                Price = productPrice,
                                PriceWithDiscount = productPriceWithDiscount,
                                PriceDiscountPercent = productPriceDiscountPercent,
                                PriceUnit = productPriceUnit,
                                Link = url,
                                IsInBox = isInBox
                            };
                            products.Add(product);
                            isInBox = false;
                        }
                    }
                    else if (sellerElements.Count() == 0)
                    {
                        // one Seller 

                        IWebElement sellerElement = driver.FindElement(By.XPath(".//div[@class='flex min-w-0 grow flex-col   border-b pb-3.5 border-white ']"));
                        var sellerNameDeliveryInfo = sellerElement.Text.Trim();
                        var sellerNameDeliveryInfoList = sellerNameDeliveryInfo.Split(new string[] { Environment.NewLine }, StringSplitOptions.None);
                        string sellerName = sellerNameDeliveryInfoList[0].Trim();
                        var sellerDeliveryInfo = sellerNameDeliveryInfoList[1].Split('(');
                        string sellerDelivery = sellerDeliveryInfo[1].Replace(")", "").Trim();

                        var warrantyElements = driver.FindElements(By.XPath("//p[@class='mr-4 text-[13px] font-medium text-primary-shade-1']"));
                        var warrantyElement = warrantyElements.First();
                        string warranty = warrantyElement.Text.Trim();

                        IReadOnlyCollection<IWebElement> priceElements = driver.FindElements(By.XPath("//div[@class='flex max-w-max flex-col items-end']"));
                        IWebElement priceElement = priceElements.First();
                        var priceElementInfo = priceElement.Text.Trim();
                        var priceElementInfoList = priceElementInfo.Split(new string[] { Environment.NewLine }, StringSplitOptions.None);

                        string productPriceUnit = "تومان";
                        long productPrice = 0;
                        int productPriceDiscountPercent = 0;
                        long productPriceWithDiscount = 0;

                        if (priceElementInfoList.Length == 2)
                        {
                            productPrice = long.Parse(priceElementInfoList[0].Trim().Replace(",", ""));
                        }
                        else
                        {
                            productPrice = long.Parse(priceElementInfoList[1].Trim().Replace(",", ""));
                            productPriceWithDiscount = long.Parse(priceElementInfoList[2].Trim().Replace(",", ""));
                            productPriceDiscountPercent = ToolsHelper.GetPercentage(productPrice, productPriceWithDiscount);
                        }

                        ProductShopViewModel product = new ProductShopViewModel()
                        {
                            Name = titles["fa"],
                            EnName = titles["en"],
                            Category = category,
                            Color = productColor,
                            Seller = sellerName,
                            DeliveryType = sellerDelivery,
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
                var httpClient = new HttpClient();
                try
                {
                    var html = await httpClient.GetStringAsync(url);
                    var htmlDocument = new HtmlDocument();
                    htmlDocument.LoadHtml(html);

                    find = true;

                    var productInfoElement = htmlDocument.DocumentNode.SelectSingleNode("//script[@id='__NEXT_DATA__']");
                    if (productInfoElement != null)
                    {
                        string productInfo = productInfoElement.InnerText.Trim();
                        if (!productInfo.IsNullOrEmpty())
                        {
                            productInfo = productInfo.UrlCorrection().ToUtf8();
                            TechnoLifeModel productItem = JsonConvert.DeserializeObject<TechnoLifeModel>(productInfo);
                            if (productItem != null)
                            {
                                var productItemData = productItem.Props.PageProps.DehydratedState.Queries.First().State.Data;
                                if (productItemData != null)
                                {
                                    TechnoLife_Data productData = JsonConvert.DeserializeObject<TechnoLife_Data>(productItemData.ToString());

                                    if (productData != null && productData.ProductInfo != null)
                                    {
                                        bool isAvailable = productData.ProductInfo.IsAvailable;
                                        if (isAvailable)
                                        {
                                            #region Title
                                            Dictionary<string, string> titles = new()
                                        {
                                            { "fa", productData.ProductInfo.Title },
                                            { "en", productData.ProductInfo.Model }
                                        };
                                            #endregion

                                            #region Category
                                            string category = productData.ProductInfo.Category.Name;
                                            #endregion

                                            #region Brand
                                            string brand = productData.ProductInfo.Brand.EnName.Trim().IsNullOrEmpty() ?
                                                           productData.ProductInfo.Brand.Name.Trim() :
                                                           productData.ProductInfo.Brand.EnName.Trim();
                                            #endregion


                                            Dictionary<string, string> inBoxSellers = new();
                                            foreach (var colorItem in productData.ProductInfo.ColorItems)
                                            {
                                                inBoxSellers.Add(colorItem.Id, colorItem.Color.Value);
                                            }

                                            var allSellers = productData.SellerItemsComponent
                                               .Where(component => component.SellerItems != null &&
                                                                   component.SellerItems.Any(item => item.Available > 0)
                                                                   )
                                               .ToList();

                                            foreach (var Seller in allSellers)
                                            {
                                                foreach (var sellerItem in Seller.SellerItems)
                                                {
                                                    if (sellerItem.Available > 0)
                                                    {
                                                        #region color
                                                        string color = Seller.Color.Value;
                                                        #endregion

                                                        #region Warranty
                                                        string warranty = sellerItem.Guarantee;
                                                        #endregion

                                                        #region Seller
                                                        string seller = sellerItem.Seller;
                                                        #endregion

                                                        #region DeliveryType
                                                        string deliveryType = sellerItem.DeliveryText;
                                                        #endregion

                                                        #region InBox
                                                        bool isInbox = inBoxSellers.ContainsKey(sellerItem.Id);
                                                        #endregion

                                                        #region Price
                                                        string productPriceUnit = "تومان";
                                                        long productPrice = (long)sellerItem.Price;
                                                        long productPriceWithDiscount = (long)sellerItem.DiscountedPrice;
                                                        int productPriceDiscountPercent = ToolsHelper.GetPercentage(productPrice, productPriceWithDiscount);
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
                                                            IsInBox = isInbox,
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

                    var words = new List<string> {
                        "too many requests",
                        "ssl connection",
                        "connection attempt failed"
                    };
                    //if (!msg.ToLower().Contains("ssl connection") && !msg.ToLower().Contains("too many requests") && !msg.ToLower().Contains("connection attempt failed"))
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
        #endregion

        #region Selenium Get Data Methods
        private Dictionary<string, string> GetNameSelenium(ChromeDriver driver)
        {
            Dictionary<string, string> result = new Dictionary<string, string>();
            try
            {
                var titleFaElement = driver.FindElement(By.Id("pdp_name"));
                result.Add("fa", titleFaElement.Text.Trim());
                try
                {
                    var titleEnElement = driver.FindElement(By.XPath("//h2[contains(@class, 'yekanbakh-en mt-3 text-sm font-medium leading-5')]"));
                    result.Add("en", titleEnElement.Text.Trim());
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

                result.Add("fa", "");
                result.Add("en", "");
            }
            return result;
        }

        private string GetCategorySelenium(ChromeDriver driver)
        {
            string result = "";
            try
            {
                var elemnts = driver.FindElements(By.XPath("//nav[@class='w-full']/ul/li"));
                if (elemnts != null && elemnts.Count > 0)
                {
                    result = elemnts[1].Text.Trim();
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
