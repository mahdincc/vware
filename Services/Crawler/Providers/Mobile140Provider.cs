using Crawler.Base;
using Crawler.Clients;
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
using System.Globalization;
using System.Linq;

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

        private readonly Mobile140ApiClient _mobile140ApiClient;

        public Mobile140Provider(Mobile140ApiClient? mobile140ApiClient = null)
        {
            _mobile140ApiClient = mobile140ApiClient ?? new Mobile140ApiClient();
        }
        #endregion

        #region Main Methods
        public async Task<List<ProductShopViewModel>> GetDataAsync(string url)
        {
            var options = Options ?? new CrawlerOptions();
            return options.Method switch
            {
                CrawlerMethod.Api => await GetDataApiAsync(url, options),
                CrawlerMethod.Selenium => await GetDataSeleniumAsync(url, options),
                _ => throw new NotSupportedException($"Crawler method {options.Method} is not supported for Mobile140.")
            };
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

        #region Api Methods
        private const string DefaultMobileWarranty = "گارانتی 18 ماهه";
        private static readonly string[] MobileCategoryIndicators = new[]
        {
            "mobile",
            "-phone",
            "phone",
            "گوشی",
            "موبایل"
        };

        private async Task<List<ProductShopViewModel>> GetDataApiAsync(string url, CrawlerOptions options)
        {
            var products = new List<ProductShopViewModel>();
            url = url.UrlCorrection();
            string? slug = ExtractSlugFromUrl(url);
            if (string.IsNullOrEmpty(slug))
            {
                Serilog.Log.Warning($"{GetThis()}: Unable to extract slug from {url}");
                return products;
            }

            int attempts = Math.Max(1, options.RepeatCount);
            for (int attempt = 1; attempt <= attempts; attempt++)
            {
                var response = await _mobile140ApiClient.GetPreviewAsync(slug);
                if (response?.Data == null)
                {
                    if (attempt == attempts)
                    {
                        Serilog.Log.Warning($"{GetThis()}: Mobile140 preview returned no data for {url} (slug={slug})");
                    }
                    continue;
                }

                return MapProductToViewModels(response.Data, url, slug);
            }

            return products;
        }

        private List<ProductShopViewModel> MapProductToViewModels(Mobile140Product product, string url, string slug)
        {
            var viewModels = new List<ProductShopViewModel>();
            if (product.Variants == null || !product.Variants.Any())
            {
                return viewModels;
            }

            foreach (var variant in product.Variants)
            {
                var option = SelectPrimaryCashOption(variant);
                if (option == null)
                {
                    continue;
                }

                viewModels.Add(MapVariantToProductShopViewModel(product, variant, option, url, slug));
            }

            return viewModels;
        }

        private ProductShopViewModel MapVariantToProductShopViewModel(Mobile140Product product, Mobile140Variant variant, Mobile140Option option, string url, string slug)
        {
            var colorAttribute = GetAttributeByTitle(variant, "رنگ");
            var warrantyAttribute = GetAttributeByTitle(variant, "گارانتی");
            var colorDisplay = NormalizeColorDisplay(colorAttribute);
            var warranty = ResolveWarranty(product, warrantyAttribute);

            var priceOriginal = option.Amount;
            var rebateAmount = option.Rebate?.Amount ?? 0;
            long priceWithDiscount = priceOriginal;
            int discountPercent = 0;
            if (rebateAmount > 0 && priceOriginal > 0)
            {
                var potentialPrice = priceOriginal - rebateAmount;
                priceWithDiscount = potentialPrice > 0 ? potentialPrice : priceOriginal;
                discountPercent = (int)Math.Round((double)rebateAmount * 100 / priceOriginal);
            }

            bool isAvailable = string.Equals(option.Stock, "inStock", StringComparison.OrdinalIgnoreCase) && option.IsShowPrice;

            var name = !string.IsNullOrWhiteSpace(product.Title) ? product.Title.Trim() : slug;
            var enName = !string.IsNullOrWhiteSpace(product.EnTitle) ? product.EnTitle.Trim() : BuildFallbackEnName(product.Slug ?? slug);
            var category = product.Category?.Display ?? product.Category?.Name ?? string.Empty;
            var brand = product.Brand?.Name ?? product.Brand?.Display ?? string.Empty;

            return new ProductShopViewModel
            {
                Link = url,
                Name = name,
                EnName = enName,
                Category = category,
                Brand = brand,
                Warranty = warranty,
                Seller = this.Name,
                SellerLink = url,
                DeliveryType = "ارسال",
                Color = colorDisplay,
                Price = priceOriginal,
                PriceWithDiscount = priceWithDiscount,
                PriceDiscountPercent = discountPercent,
                PriceUnit = "IRR",
                IsInBox = isAvailable,
                Status = option.Stock,
            };
        }

        private static Mobile140Option? SelectPrimaryCashOption(Mobile140Variant variant)
        {
            return variant.Options?
                .Where(option => option != null && option.IsShowPrice && option.Type == null)
                .OrderBy(option => option.Amount)
                .FirstOrDefault();
        }

        private static Mobile140Attribute? GetAttributeByTitle(Mobile140Variant variant, string title)
        {
            return variant.Attributes?
                .FirstOrDefault(attr => string.Equals(attr.Title?.Trim(), title, StringComparison.OrdinalIgnoreCase));
        }

        private static string NormalizeColorDisplay(Mobile140Attribute? attribute)
        {
            var display = attribute?.Display?.Trim();
            if (!string.IsNullOrEmpty(display))
            {
                return display;
            }

            var name = attribute?.Name?.Trim();
            return !string.IsNullOrEmpty(name) ? name : string.Empty;
        }

        private string? ResolveWarranty(Mobile140Product product, Mobile140Attribute? warrantyAttribute)
        {
            var display = warrantyAttribute?.Display?.Trim();
            if (!string.IsNullOrEmpty(display))
            {
                return display;
            }

            var name = warrantyAttribute?.Name?.Trim();
            if (!string.IsNullOrEmpty(name))
            {
                return name;
            }

            return IsMobileCategory(product) ? DefaultMobileWarranty : null;
        }

        private bool IsMobileCategory(Mobile140Product product)
        {
            var name = product.Category?.Name;
            var display = product.Category?.Display;

            if (!string.IsNullOrEmpty(name))
            {
                var normalizedName = name.ToLowerInvariant();
                if (MobileCategoryIndicators.Any(keyword => normalizedName.Contains(keyword)))
                {
                    return true;
                }
            }

            if (!string.IsNullOrEmpty(display))
            {
                var normalizedDisplay = display.ToLowerInvariant();
                if (normalizedDisplay.Contains("گوشی موبایل") || normalizedDisplay.Contains("گوشی"))
                {
                    return true;
                }
            }

            return false;
        }

        private static string BuildFallbackEnName(string? slug)
        {
            if (string.IsNullOrWhiteSpace(slug))
            {
                return string.Empty;
            }

            var candidate = slug.Replace("-", " ").Replace("_", " ").Trim();
            return CultureInfo.InvariantCulture.TextInfo.ToTitleCase(candidate);
        }

        private static string? ExtractSlugFromUrl(string url)
        {
            if (!Uri.TryCreate(url, UriKind.Absolute, out var uri))
            {
                if (!Uri.TryCreate("https://mobile140.com" + url, UriKind.Absolute, out uri))
                {
                    return null;
                }
            }

            var segments = uri.AbsolutePath.Split('/', StringSplitOptions.RemoveEmptyEntries);
            if (segments.Length == 0)
            {
                return null;
            }

            return segments.Last();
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
