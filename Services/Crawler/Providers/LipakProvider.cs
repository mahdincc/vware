using Crawler.Base;
using Crawler.Interfaces;
using Crawler.Models.Domains;
using Domains.Enums;
using Domains.Models.Crawler;
using Domains.ViewModels;
using GiliX.Common;
using OpenQA.Selenium;
using OpenQA.Selenium.Chrome;
using OpenQA.Selenium.Interactions;

namespace Crawler.Providers
{
    public class LipakProvider : BaseProvider, IShopFactory
    {
        #region Fields and Variables
        public string Name => "لیپک";

        public ConsoleColor Color => ConsoleColor.DarkYellow;

        public string BaseUrl => "https://lipak.com/";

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
                //case CrawlerMethod.HtmlAgilityPack:
                //    products = await GetDataHtmlAgilityPackAsync(url, options);
                //    break;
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
                ByMain = By.XPath("//div[@data-v-cc7157e2]"),
                ByUnavailable = By.XPath("//img[contains(@src, 'red-shoping-cart')]"),
                ByError404 = By.XPath("//img[contains(@src, 'not-found')]")
            };
            var driver = await InitializeCrawler(url, options, locators);
            if (driver == null)
            {
                return products;
            }

            try
            {
                #region Category and Brand
                string productCategory = "";
                string productBrand = "";
                IReadOnlyCollection<IWebElement> categoryElements = driver.FindElements(By.XPath("//ul[contains(@class, 'breadcrumbs-container')]/li"));
                if (categoryElements != null && categoryElements.Count > 0)
                {
                    productCategory = categoryElements.Skip(1).First().Text.Trim();
                    productBrand = categoryElements.Skip(2).First().Text.Trim();
                }
                #endregion

                #region Title
                string productNameFa = categoryElements.Last().Text.Trim();
                IWebElement productEnNameElement = driver.FindElement(By.CssSelector("div.text-accent.font-weight-medium.text-caption.text-no-wrap"));
                string productNameEn = productEnNameElement.Text.Trim();
                #endregion

                var colorElements = driver.FindElements(By.XPath("//div[contains(@class, 'lpv-color')]"));
                foreach (var colorElement in colorElements)
                {
                    //IJavaScriptExecutor executor = (IJavaScriptExecutor)driver;
                    //executor.ExecuteScript("arguments[0].click();", colorElement);
                    try
                    {
                        Actions actions = new Actions(driver);
                        actions.MoveToElement(colorElement);
                        actions.Perform();

                        colorElement.Click();
                        await Task.Delay(300);

                        IWebElement divColorElement = driver.FindElement(By.XPath("//div[contains(text(), 'رنگ انتخابی')]"));
                        string color = divColorElement.Text.Replace(":", "").Replace("رنگ انتخابی", "").Trim();

                        #region Warranty Price
                        List<ProductWarrantyViewModel> warrantyPriceList = GetWarrantyPriceList(driver);
                        foreach (var warrantyPrice in warrantyPriceList)
                        {
                            if (warrantyPrice.Price != null)
                            {
                                ProductShopViewModel product = new ProductShopViewModel();
                                product.Color = color;
                                product.Warranty = warrantyPrice.Warranty;

                                product.Name = productNameFa ?? productNameEn;
                                product.EnName = productNameEn;
                                product.Category = productCategory;
                                product.Brand = productBrand;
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
                    catch { }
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
        #endregion

        #region Get Data Methods
        private List<ProductWarrantyViewModel> GetWarrantyPriceList(ChromeDriver driver)
        {
            List<ProductWarrantyViewModel> warrantyList = new();
            try
            {
                var warrantyElements = driver.FindElements(By.XPath("//div[contains(@class, 'v-selection-control__input')]/input"));
                foreach (var warrantyElement in warrantyElements)
                {
                    Actions actions = new Actions(driver);
                    actions.MoveToElement(warrantyElement);
                    actions.Perform();

                    warrantyElement.Click();
                    Thread.Sleep(800);

                    string warranty = warrantyElement.GetAttribute("value").Trim();
                    if (!string.IsNullOrEmpty(warranty))
                    {
                        ProductWarrantyViewModel model = new()
                        {
                            Warranty = warranty,
                            Price = GetPrice(driver)
                        };
                        warrantyList.Add(model);
                    }
                }
            }
            catch (Exception ex)
            {
                var msg = ex.Message;
                if (ex.InnerException != null && !string.IsNullOrEmpty(ex.InnerException.Message))
                {
                    msg += ", Inner: " + ex.InnerException.Message;
                }
                //Serilog.Log.Error($"{GetThis()}: {msg}");
            }
            return warrantyList;
        }

        private ProductPriceViewModel? GetPrice(ChromeDriver driver)
        {
            ProductPriceViewModel priceList = new();
            try
            {
                var priceElement = driver.FindElement(By.XPath("//div[contains(@class, 'card-invoice-summary-inner')]"));
                var priceText = priceElement.Text;
                var priceTextList = priceText.Replace("تومان", "").Replace(",", "").Split("\r\n");

                if (priceTextList.Length == 3)
                {
                    priceList.Price = long.Parse(priceTextList[1].Trim());
                }
                else if (priceTextList.Length > 3)
                {
                    priceList.Price = long.Parse(priceTextList[1].Trim());
                    priceList.PriceWithDiscount = long.Parse(priceTextList[5].Trim());
                    decimal discount = priceList.Price - priceList.PriceWithDiscount;
                    decimal discountPercentage = (discount / priceList.Price) * 100;
                    priceList.PriceDiscountPercent = (int)Math.Ceiling(discountPercentage);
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
                //Serilog.Log.Error($"{GetThis()}: {msg}");
                return null;
            }
            return priceList;
        }
        #endregion
    }
}
