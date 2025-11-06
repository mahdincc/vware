using Crawler.Base;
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

namespace Crawler.Providers
{
    public class GooshiOnlineProvider : BaseProvider, IShopFactory
    {
        #region Fields and Variables
        public string Name => "گوشی آنلاین";

        public ConsoleColor Color => ConsoleColor.Red;

        public string BaseUrl => "https://gooshi.online/";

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

                    var unavailableElement = htmlDocument.DocumentNode.SelectSingleNode("//div[contains(@class, 'product-sidebar-info')]/div[@class='product-price-wrap text-center']/h5[@class='product-price']");
                    if (unavailableElement != null)
                    {
                        #region Title
                        var titles = GetName(htmlDocument);
                        #endregion

                        #region Category
                        string category = GetCategory(htmlDocument);
                        #endregion

                        var colorElements = htmlDocument.DocumentNode.SelectNodes("//label[@class='product-attribute-label' and .//input[contains(@value, 'رنگ:')]]");
                        foreach (var colorElement in colorElements)
                        {
                            #region color
                            string color = colorElement.InnerText.Trim();
                            #endregion

                            List<GooshiOnlineModel> productInfoList = new();
                            var productInfoElements = htmlDocument.DocumentNode.SelectNodes($"//select[@id='variant']/option[@data-price!='0']");
                            if (productInfoElements != null)
                            {
                                var productInfoElementsNew = productInfoElements.Where(q => q.InnerText.Contains($"رنگ: {color}")).ToList();

                                foreach (var productInfoElement in productInfoElementsNew)
                                {
                                    var price = productInfoElement.GetAttributeValue("data-price", string.Empty); //8949000
                                    var comparePrice = productInfoElement.GetAttributeValue("data-compare-price", string.Empty); //9250000
                                    var discount = productInfoElement.GetAttributeValue("data-discount", string.Empty); //4

                                    string optionText = productInfoElement.InnerText.Trim();
                                    optionText = optionText.Replace("\r\n", "").Replace("\t", "").Trim();
                                    optionText = optionText.Replace("رنگ:", "").Replace("گارانتی:", "").Replace("پارت نامبر:", "").Trim();

                                    var txtInfo = optionText.Split('،');
                                    GooshiOnlineModel productInfo = new GooshiOnlineModel()
                                    {
                                        Color = txtInfo[0].Trim(),
                                        Warranty = txtInfo[1].Trim(),
                                        PartNumber = (txtInfo.Length > 2) ? txtInfo[2].Trim() : null,
                                        Price = long.Parse(price),
                                        ComparePrice = long.Parse(comparePrice),
                                        Discount = int.Parse(discount)
                                    };
                                    productInfoList.Add(productInfo);
                                }
                            }
                            if (productInfoList.Count > 0)
                            {
                                var itemWithMinPrice = productInfoList.OrderBy(q => q.Price).FirstOrDefault();
                                if (itemWithMinPrice != null)
                                {
                                    #region Warranty
                                    string warranty = itemWithMinPrice.Warranty;
                                    #endregion

                                    #region Price
                                    string productPriceUnit = "تومان";
                                    long productPrice = 0;
                                    int productPriceDiscountPercent = 0;
                                    long productPriceWithDiscount = 0;

                                    if (itemWithMinPrice.Discount > 0)
                                    {
                                        productPriceWithDiscount = itemWithMinPrice.Price;
                                        productPrice = itemWithMinPrice.ComparePrice;
                                        productPriceDiscountPercent = itemWithMinPrice.Discount;
                                    }
                                    else
                                    {
                                        productPrice = itemWithMinPrice.Price;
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

                    if (!msg.ToLower().Contains("ssl connection") && !msg.ToLower().Contains("too many requests") && !msg.ToLower().Contains("connection attempt failed"))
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
                ByMain = By.XPath("//form/div/div/h1[@class='product-title']"),
                ByUnavailable = By.XPath("//div[contains(@class, 'product-sidebar-info')]/div[@class='product-price-wrap text-center' and normalize-space(.)='']"),
                ByError404 = By.XPath("//i[@class='icon sad']")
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

                //List<string> colorItems = new List<string>();
                var colorElements = driver.FindElements(By.XPath("//label[@class='product-attribute-label' and .//input[contains(@value, 'رنگ:')]]"));
                foreach (var colorElement in colorElements)
                {
                    //colorItems.Add(colorElement.Text.Trim());
                    #region color
                    string color = colorElement.Text.Trim();
                    #endregion

                    List<GooshiOnlineModel> productInfoList = new();
                    IReadOnlyCollection<IWebElement> productInfoElements = driver.FindElements(By.XPath($"//select[@id='variant']/option[@data-price!='0' and contains(text(), 'رنگ: {color}')]"));
                    foreach (var productInfoElement in productInfoElements)
                    {
                        var price = productInfoElement.GetAttribute("data-price"); //8949000
                        var comparePrice = productInfoElement.GetAttribute("data-compare-price"); //9250000
                        var discount = productInfoElement.GetAttribute("data-discount"); //4
                        var jsExecutor = (IJavaScriptExecutor)driver;
                        string optionText = productInfoElement.Text.Trim();
                        if (string.IsNullOrEmpty(optionText))
                        {
                            optionText = (string)jsExecutor.ExecuteScript("return arguments[0].innerText;", productInfoElement);
                            optionText = optionText.Replace("\r\n", "").Replace("\t", "").Trim();
                            optionText = optionText.Replace("رنگ:", "").Replace("گارانتی:", "").Replace("پارت نامبر:", "").Trim();
                        }
                        var txtInfo = optionText.Split('،');
                        GooshiOnlineModel productInfo = new GooshiOnlineModel()
                        {
                            Color = txtInfo[0].Trim(),
                            Warranty = txtInfo[1].Trim(),
                            PartNumber = (txtInfo.Length > 2) ? txtInfo[2].Trim() : null,
                            Price = long.Parse(price),
                            ComparePrice = long.Parse(comparePrice),
                            Discount = int.Parse(discount)
                        };
                        productInfoList.Add(productInfo);
                    }
                    if (productInfoList.Count > 0)
                    {
                        var itemWithMinPrice = productInfoList.OrderBy(q => q.Price).FirstOrDefault();
                        if (itemWithMinPrice != null)
                        {
                            #region Warranty
                            string warranty = itemWithMinPrice.Warranty;
                            #endregion

                            #region Price
                            string productPriceUnit = "تومان";
                            long productPrice = 0;
                            int productPriceDiscountPercent = 0;
                            long productPriceWithDiscount = 0;

                            if (itemWithMinPrice.Discount > 0)
                            {
                                productPriceWithDiscount = itemWithMinPrice.Price;
                                productPrice = itemWithMinPrice.ComparePrice;
                                productPriceDiscountPercent = itemWithMinPrice.Discount;
                            }
                            else
                            {
                                productPrice = itemWithMinPrice.Price;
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

                #region old
                //if (colorItems.Count > 0)
                //{
                //    List<GooshiOnlineModel> productInfoList = new();

                //    IReadOnlyCollection<IWebElement> productInfoElements1 = driver.FindElements(By.XPath("//select[@id='variant']/option"));
                //    IReadOnlyCollection<IWebElement> productInfoElements = driver.FindElements(By.XPath("//select[@id='variant']/option[@data-price!='0']"));
                //    IReadOnlyCollection<IWebElement> productInfoElements2 = driver.FindElements(By.XPath($"//select[@id='variant']/option[@data-price!='0' and contains(text(), 'رنگ: {colorItems[1]}')]"));

                //    foreach (var productInfoElement in productInfoElements)
                //    {
                //        //data-price if no discount  =>  data-discount="0"
                //        var price = productInfoElement.GetAttribute("data-price"); //8949000
                //        var comparePrice = productInfoElement.GetAttribute("data-compare-price"); //9250000
                //        var discount = productInfoElement.GetAttribute("data-discount"); //4

                //        var jsExecutor = (IJavaScriptExecutor)driver;
                //        string optionText = productInfoElement.Text.Trim();
                //        if (string.IsNullOrEmpty(optionText))
                //        {
                //            optionText = (string)jsExecutor.ExecuteScript("return arguments[0].innerText;", productInfoElement);
                //            optionText = optionText.Replace("\r\n", "").Replace("\t", "").Trim();
                //            optionText = optionText.Replace("رنگ:", "").Replace("گارانتی:", "").Replace("پارت نامبر:", "").Trim();
                //        }
                //        var txtInfo = optionText.Split('،');

                //        GooshiOnlineModel productInfo = new GooshiOnlineModel()
                //        {
                //            Color = txtInfo[0].Trim(),
                //            Warranty = txtInfo[1].Trim(),
                //            PartNumber = (txtInfo.Length > 2) ? txtInfo[2].Trim() : null,
                //            Price = long.Parse(price),
                //            ComparePrice = long.Parse(comparePrice),
                //            Discount = int.Parse(discount)
                //        };
                //        productInfoList.Add(productInfo);
                //    }
                //    if (productInfoList.Count > 0)
                //    {
                //        // chech color and find the lowst price
                //        foreach (var colorItem in colorItems)
                //        {
                //            var itemWithMinPrice = productInfoList
                //                                    .Where(q => q.Color == colorItem && q.Price > 0)
                //                                    .OrderBy(q => q.Price)
                //                                    .FirstOrDefault();
                //            if (itemWithMinPrice != null)
                //            {
                //                #region color
                //                string color = itemWithMinPrice.Color;
                //                #endregion

                //                #region Warranty
                //                string warranty = itemWithMinPrice.Warranty;
                //                #endregion

                //                #region Price
                //                string productPriceUnit = "تومان";
                //                long productPrice = 0;
                //                int productPriceDiscountPercent = 0;
                //                long productPriceWithDiscount = 0;

                //                if (itemWithMinPrice.Discount > 0)
                //                {
                //                    productPriceWithDiscount = itemWithMinPrice.Price;
                //                    productPrice = itemWithMinPrice.ComparePrice;
                //                    productPriceDiscountPercent = itemWithMinPrice.Discount;
                //                }
                //                else
                //                {
                //                    productPrice = itemWithMinPrice.Price;
                //                }
                //                #endregion

                //                ProductShopViewModel product = new ProductShopViewModel()
                //                {
                //                    Name = titles["fa"],
                //                    EnName = titles["en"],
                //                    Category = category,
                //                    Color = color,
                //                    Seller = this.Name,
                //                    DeliveryType = "اکسپرس",
                //                    Warranty = warranty,
                //                    Price = productPrice,
                //                    PriceWithDiscount = productPriceWithDiscount,
                //                    PriceDiscountPercent = productPriceDiscountPercent,
                //                    PriceUnit = productPriceUnit,
                //                    Link = url,
                //                    IsInBox = true
                //                };
                //                products.Add(product);
                //            }
                //        }
                //    }
                //}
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
        #endregion

        #region HtmlAgilityPack Get Data Methods
        private Dictionary<string, string> GetName(HtmlDocument htmlDocument)
        {
            Dictionary<string, string> result = new Dictionary<string, string>();
            try
            {
                var titleFa = htmlDocument.DocumentNode.SelectSingleNode("//form/div/div/h1[@class='product-title']");
                if (titleFa != null)
                {
                    result.Add("fa", titleFa.InnerText.Trim());
                }
                else
                {
                    result.Add("fa", "");
                }
                var titleEn = htmlDocument.DocumentNode.SelectSingleNode("//form/div/div/div/h4[@class='product-caption']");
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
                var categoryElements = htmlDocument.DocumentNode.SelectNodes("//ol[@class='breadcrumb']/li");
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

        #region Selenium Get Data Methods
        private Dictionary<string, string> GetNameSelenium(ChromeDriver driver)
        {
            Dictionary<string, string> result = new Dictionary<string, string>();
            try
            {
                var titleFa = driver.FindElement(By.XPath("//form/div/div/h1[@class='product-title']"));
                result.Add("fa", titleFa.Text.Trim());
                try
                {
                    var titleEn = driver.FindElement(By.XPath("//form/div/div/div/h4[@class='product-caption']"));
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
                IReadOnlyCollection<IWebElement> categoryElements = driver.FindElements(By.XPath("//ol[@class='breadcrumb']/li"));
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
    }
}
