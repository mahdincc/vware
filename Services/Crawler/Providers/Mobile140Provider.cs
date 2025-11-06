using Crawler.Base;
using Crawler.Interfaces;
using Crawler.Models.Domains;
using Domains.Enums;
using Domains.Models.Crawler;
using Domains.ViewModels;
using GiliX.Common;
using OpenQA.Selenium;
using OpenQA.Selenium.Chrome;
using OpenQA.Selenium.Support.UI;
using SeleniumExtras.WaitHelpers;
using System;

namespace Crawler.Providers
{
    public class Mobile140Provider : BaseProvider, IShopFactory
    {
        #region Fields and Variables
        public string Name => "۱۴۰ موبایل";

        public ConsoleColor Color => ConsoleColor.Blue;

        public string BaseUrl => "https://www.mobile140.com/";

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

            //driver.Navigate().GoToUrl(url);
            //await Task.Delay(500);

            CrawlerLocators locators = new CrawlerLocators
            {
                ByMain = By.CssSelector("div[class*='single__product__headline']"),
                ByUnavailable = By.CssSelector("button[class*='productPage__item--btn']"),
                ByError404 = By.CssSelector("a[class*='page404']")
            };
            var driver = await InitializeCrawler(url, options, locators);
            if (driver == null)
            {
                return products;
            }

            try
            {

                #region Title
                var titles = await GetName(driver);
                #endregion

                #region Category
                var elementCategory = driver.FindElement(By.XPath("//div[@class='single__product__directory']/ul[@class='list-unstyled']/li[contains(text(), 'دسته بندی')]"));
                string category = elementCategory.Text.Replace(":", "").Replace("دسته بندی", "").Trim();
                #endregion

                #region Brand
                var elementBrand = driver.FindElement(By.XPath("//div[@class='single__product__directory']/ul[@class='list-unstyled']/li[contains(text(), 'برند')]"));
                string brand = elementCategory.Text.Replace(":", "").Replace("برند", "").Trim();
                #endregion

                var colorElements = driver.FindElements(By.Name("color"));

                var colorNameList = new List<string>();
                foreach (var colorElement in colorElements)
                {
                    colorNameList.Add(colorElement.GetDomAttribute("data-title"));
                }

                //var d = driver.FindElement(By.XPath("//input[@data-title='آبی']"));

                //foreach (var colorElement in colorElements)
                foreach (var colorName in colorNameList)
                {
                    ProductShopViewModel product = new ProductShopViewModel();

                    IWebElement colorElement;

                    #region Color
                    try
                    {
                        colorElement = driver.FindElement(By.XPath("//input[@data-title='" + colorName + "']"));
                        product.Color = colorElement.GetDomAttribute("data-title");
                    }
                    catch
                    {
                        colorElement = driver.FindElement(By.XPath("//input[@data-title='" + colorName + "']"));
                        product.Color = colorElement.GetDomAttribute("data-title");
                    }

                    //product.Color = colorElement.GetDomAttribute("data-title");
                    #endregion

                    #region Click
                    //colorElement.Click();
                    //Actions actions = new Actions(driver);
                    //actions.MoveToElement(colorElement).Click().Perform();
                    //actions.MoveToElement(colorElement).Perform();

                    //IJavaScriptExecutor js = (IJavaScriptExecutor)driver;
                    //js.ExecuteScript("var evt = document.createEvent('MouseEvents');" + "evt.initMouseEvent('click',true, true, window, 0, 0, 0, 0, 0, false, false, false, false, 0,null);" + "arguments[0].dispatchEvent(evt);", colorElement);

                    //Actions actions = new Actions(driver);
                    //actions.MoveToElement(colorElement).MoveByOffset(colorElement.Location.X, colorElement.Location.Y).Click().Perform();

                    IJavaScriptExecutor executor = (IJavaScriptExecutor)driver;
                    executor.ExecuteScript("arguments[0].click();", colorElement);

                    #endregion

                    #region Wait

                    WebDriverWait wait = new WebDriverWait(driver, TimeSpan.FromSeconds(5));

                    wait.IgnoreExceptionTypes(typeof(NoSuchElementException));
                    //wait.Until(driver => ExpectedConditions.ElementIsVisible(By.Name("color")));
                    //wait.Until(ExpectedConditions.ElementExists(By.Name("color")));
                    wait.Until(ExpectedConditions.ElementExists(By.CssSelector("div[class='single__product__attributes']")));

                    //wait.Until(SeleniumExtras.WaitHelpers.ExpectedConditions.InvisibilityOfElementLocated(By.Name("color")));

                    await Task.Delay(500);
                    #endregion

                    #region Warranty
                    var warrantyElement = driver.FindElement(By.XPath("//div[@class='single__product__params']/div[@class='single__product__spec']/div[@class='single__product__guarantee']"));
                    product.Warranty = warrantyElement.Text.Trim();
                    #endregion

                    #region Price
                    try
                    {
                        var priceElement = driver.FindElement(By.XPath("//div[@class='single__product__params']/div[@class='single__product__price']/span[@class='single__product__price--old']"));
                        var listPrice = priceElement.Text.Trim().Split(" ");
                        product.PriceUnit = listPrice[1].Trim();
                        product.Price = long.Parse(listPrice[0].Trim().Replace(",", "").PersianToEnglish());

                        var priceWithDiscountElement = driver.FindElement(By.XPath("//div[@class='single__product__params']/div[@class='single__product__price']/span[@class='single__product__price--new']"));
                        var priceWithDiscount = priceWithDiscountElement.Text.Trim().Replace(",", "").Replace("تومان", "").PersianToEnglish();
                        product.PriceWithDiscount = long.Parse(priceWithDiscount);

                        var priceDiscountPercentElement = driver.FindElement(By.XPath("//div[@class='single__product__params']/div[@class='single__product__price']/span[@class='single__product__price--offer']"));
                        var priceDiscountPercent = priceDiscountPercentElement.Text.Replace("٪", "").Trim().PersianToEnglish();
                        product.PriceDiscountPercent = int.Parse(priceDiscountPercent);
                    }
                    catch
                    {
                        var priceElement = driver.FindElement(By.XPath("//div[@class='single__product__params']/div[@class='single__product__price']/span[@class='single__product__price--new']"));
                        var listPrice = priceElement.Text.Trim().Split(" ");
                        product.PriceUnit = listPrice[1].Trim();
                        product.Price = long.Parse(listPrice[0].Trim().Replace(",", "").PersianToEnglish());
                    }

                    #endregion

                    product.Name = titles["fa"];
                    product.EnName = titles["en"];
                    product.Category = category;
                    product.Seller = this.Name;
                    product.DeliveryType = "اکسپرس";
                    product.IsInBox = true;
                    product.Link = url;
                    product.Brand = brand;

                    products.Add(product);
                }

                //var findColorList = driver.FindElements(By.CssSelector("label[class='select_color__label']"));
                //foreach (var colorElement in findColorList)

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
        private async Task<Dictionary<string, string>> GetName(ChromeDriver driver)
        {
            Dictionary<string, string> result = new Dictionary<string, string>();
            try
            {
                var titleDivElement = driver.FindElement(By.CssSelector("div[class*='single__product__headline']"));
                var listTitle = titleDivElement.Text.Trim().Split("\r\n");
                if (listTitle != null)
                {
                    if (listTitle.Length > 0 && !string.IsNullOrEmpty(listTitle[0]))
                    {
                        result.Add("fa", listTitle[0]);
                    }
                    else
                    {
                        result.Add("fa", "");
                    }

                    if (listTitle.Length > 1 && !string.IsNullOrEmpty(listTitle[1]))
                    {
                        result.Add("en", listTitle[1]);
                    }
                    else
                    {
                        result.Add("en", "");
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
                Serilog.Log.Error(msg, DateTimeOffset.Now);
                //dt = null;
            }
            return result;
        }
        #endregion
    }
}
