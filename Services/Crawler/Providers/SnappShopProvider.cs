using Crawler.Interfaces;
using OpenQA.Selenium.Chrome;
using OpenQA.Selenium;
using Domains.ViewModels;
using OpenQA.Selenium.Interactions;
using Crawler.Base;
using Domains.Models.Crawler;
using Crawler.Models.Domains;
using GiliX.Common;
using Newtonsoft.Json;
using Crawler.Models.Shops;
using Domains.Enums;
using Domains.ViewModels.TapsiShop;

namespace Crawler.Provider
{
    public class SnappShopProvider : BaseProvider, IShopFactory
    {
        #region Fields and Variables
        public string Name => "اسنپ شاپ";

        public ConsoleColor Color => ConsoleColor.Magenta;

        public string BaseUrl => "https://snappshop.ir/";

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
        public async Task<ProductShopViewModel?> GetCustomizedDataAsync(ChromeDriver driver, string url, decimal delay, string sellerName, string color, string warranty)
        {
            url = url.UrlCorrection();
            ProductShopViewModel? product = null;
            try
            {
                if (!url.Contains(BaseUrl))
                {
                    url = BaseUrl + url;
                }

                driver.Navigate().GoToUrl(url);
                await Task.Delay((int)(delay * 1000));

                var findColorList = driver.FindElements(By.CssSelector("div[class*='RadioButton_module_radio']"));
                //var findColorList2 = driver.FindElements(By.CssSelector("div[class*='Tooltip_tooltip-body']"));
                //foreach (var colorFind in findColorList2)
                //{
                //    var productColor = colorFind.Text.Replace("رنگ", "").Trim();
                //}

                int index = 0;
                bool find = false;



                foreach (var colorFind in findColorList)
                {
                    //var rect = (Dictionary<string, object>)((IJavaScriptExecutor)driver).ExecuteScript("return arguments[0].getBoundingClientRect();", colorFind);
                    //var x = Convert.ToInt32(rect["x"]);
                    //var y = Convert.ToInt32(rect["y"]);
                    //var width = Convert.ToInt32(rect["width"]);
                    //var height = Convert.ToInt32(rect["height"]);
                    //Serilog.Log.Information($"Element position: ({x}, {y}), size: ({width}x{height})");
                    //Serilog.Log.Information($"Trying to click element at position: ({colorFind.Location.X}, {colorFind.Location.Y})");

                    //((IJavaScriptExecutor)driver).ExecuteScript("arguments[0].scrollIntoView(true);", colorFind);
                    //await Task.Delay(500); // Give some time for the scroll action
                    //((IJavaScriptExecutor)driver).ExecuteScript("arguments[0].click();", colorFind);
                    //await Task.Delay(500);

                    Actions actions = new Actions(driver);
                    actions.MoveToElement(colorFind);
                    actions.Perform();

                    colorFind.Click();

                    //executor.ExecuteScript("arguments[0].click();", colorFind);

                    await Task.Delay((int)(delay * 1000));

                    var productColor = colorFind.Text.Replace("رنگ", "").Trim();

                    Serilog.Log.Information("GetCustomizedDataAsync => Color: " + color + " | Product Color: " + productColor);

                    if (productColor == color)
                    {
                        IReadOnlyCollection<IWebElement> sectionSelerElements;
                        try
                        {
                            var btnElement = driver.FindElement(By.XPath("//div[span[contains(text(), 'فروشنده دیگر')]]"));
                            //btnElement.Click();
                            IJavaScriptExecutor executor = (IJavaScriptExecutor)driver;
                            executor.ExecuteScript("arguments[0].click();", btnElement);
                            await Task.Delay((int)(delay * 1000));
                        }
                        catch { }

                        try
                        {
                            //var selerElements = driver.FindElements(By.XPath("//div[contains(@class, 'SellerItem_seller__body') and contains(., '" + sellerName.Trim() + "')]"));

                            sectionSelerElements = driver.FindElements(By.XPath("//div[contains(@class, 'VendorBox_vendor-box-desktop__container')]/section"));

                            foreach (var sellerElement in sectionSelerElements)
                            {
                                var sellerInfo = sellerElement.Text;
                                var sellerInfoList = sellerInfo.Split(new string[] { Environment.NewLine }, StringSplitOptions.None);
                                var productSeller = sellerInfoList[0].Trim();

                                Serilog.Log.Information("GetCustomizedDataAsync => Seler: " + sellerName + " | Product Seller: " + productSeller);

                                if (productSeller == sellerName)
                                {
                                    find = true;
                                    var productWarranty = sellerInfoList[2].Trim();
                                    var deliveryType = "";
                                    long productPrice = 0;
                                    int productPriceDiscountPercent = 0;
                                    var productPriceUnit = "";
                                    long productPriceWithDiscount = 0;

                                    if (sellerInfoList[3].Contains("اکسپرس") || sellerInfoList[3].Contains("عادی"))
                                    {
                                        deliveryType = sellerInfoList[3].Trim();
                                    }
                                    if (sellerInfoList[5].Contains("اکسپرس") || sellerInfoList[5].Contains("عادی"))
                                    {
                                        deliveryType += " - " + sellerInfoList[5].Trim();
                                    }

                                    if (sellerInfo.Contains("%"))
                                    {
                                        if (deliveryType.Contains(" - "))
                                        {
                                            productPriceUnit = sellerInfoList[9].Trim();
                                            productPriceDiscountPercent = int.Parse(sellerInfoList[7].Replace("%", "").Trim());
                                            productPrice = long.Parse(sellerInfoList[10].Trim().Replace(",", ""));
                                            productPriceWithDiscount = long.Parse(sellerInfoList[8].Trim().Replace(",", ""));
                                        }
                                        else
                                        {
                                            productPriceUnit = sellerInfoList[7].Trim();
                                            productPrice = long.Parse(sellerInfoList[8].Trim().Replace(",", ""));
                                            productPriceWithDiscount = long.Parse(sellerInfoList[6].Trim().Replace(",", ""));
                                        }
                                    }
                                    else
                                    {
                                        if (deliveryType.Contains(" - "))
                                        {
                                            productPriceUnit = sellerInfoList[8].Trim();
                                            productPrice = long.Parse(sellerInfoList[7].Trim().Replace(",", ""));

                                        }
                                        else
                                        {
                                            productPriceUnit = sellerInfoList[6].Trim();
                                            productPrice = long.Parse(sellerInfoList[5].Trim().Replace(",", ""));
                                        }
                                    }
                                    product = new ProductShopViewModel();
                                    //product.Name = titles["fa"];
                                    //product.EnName = titles["en"];
                                    //product.Category = category;
                                    product.Color = productColor;
                                    product.Seller = sellerInfoList[0].Trim();
                                    product.DeliveryType = deliveryType;
                                    product.Warranty = sellerInfoList[2].Trim();
                                    product.Price = productPrice;
                                    product.PriceWithDiscount = productPriceWithDiscount;
                                    product.PriceDiscountPercent = productPriceDiscountPercent;
                                    product.PriceUnit = productPriceUnit;
                                    if (index == 1)
                                    {
                                        product.IsInBox = true;
                                    }
                                    else
                                    {
                                        product.IsInBox = false;
                                    }

                                    Serilog.Log.Information("Find Product: Price: " + product.Price + " | PriceWithDiscount: " + product.PriceWithDiscount + " | url: " + url);
                                    break;
                                }
                            }
                        }
                        catch (Exception ex)
                        {
                            var msg = "GetCustomizedDataAsync (2) => " + ex.Message;
                            if (ex.InnerException != null && !string.IsNullOrEmpty(ex.InnerException.Message))
                            {
                                msg += ", Inner: " + ex.InnerException.Message;
                            }
                            Serilog.Log.Error(msg);
                        }
                    }
                    if (find)
                    {
                        break;
                    }
                }
            }
            catch (Exception ex)
            {
                var msg = "GetCustomizedDataAsync (1) => " + ex.Message;
                if (ex.InnerException != null && !string.IsNullOrEmpty(ex.InnerException.Message))
                {
                    msg += ", Inner: " + ex.InnerException.Message;
                }
                //_logger.Error(msg, DateTimeOffset.Now);
                Serilog.Log.Error(msg);
                product = null;
            }
            return product;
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
                var findColorList = driver.FindElements(By.CssSelector("div[class*='RadioButton_module_radio']"));

                if (findColorList == null || findColorList.Count == 0)
                {
                    return await GetDataWithoutColorAsync(driver);
                }

                #region Title
                var titles = GetName(driver);
                #endregion

                #region Category
                var category = GetCategory(driver);
                #endregion

                #region Brand
                var elementBrand = driver.FindElements(By.XPath("//section[@id='pdp-details-breadcrumbs']/ul/li"));
                string brand = elementBrand.FirstOrDefault() != null ? elementBrand.FirstOrDefault().Text.Trim() : "";
                #endregion

                int index = 0;
                foreach (var color in findColorList)
                {
                    index = 1;

                    Actions actions = new Actions(driver);
                    actions.MoveToElement(color);
                    actions.Perform();

                    color.Click();

                    await Task.Delay(500);

                    var productColor = color.Text.Replace("رنگ", "").Trim();

                    //Find Seller
                    IReadOnlyCollection<IWebElement> sectionSelerElements;
                    try
                    {
                        var btnElement = driver.FindElement(By.XPath("//div[span[contains(text(), 'فروشنده دیگر')]]"));
                        //btnElement.Click();
                        IJavaScriptExecutor executor = (IJavaScriptExecutor)driver;
                        executor.ExecuteScript("arguments[0].click();", btnElement);
                        await Task.Delay(500);

                        sectionSelerElements = driver.FindElements(By.XPath("//div[contains(@class, 'VendorBox_vendor-box-desktop__container')]/section"));
                    }
                    catch
                    {
                        sectionSelerElements = driver.FindElements(By.XPath("//div[contains(@class, 'VendorBox_vendor-box-desktop__container')]/section"));
                    }


                    foreach (var sellerElement in sectionSelerElements)
                    {
                        ProductShopViewModel product = new ProductShopViewModel();

                        //var sellerTitle = sellerElement.FindElement(By.XPath("//div[contains(@class, 'SellerItem_seller__info')]//a"));
                        //var sellerWarranty = sellerElement.FindElement(By.XPath("//div[contains(@class, 'VendorBox_vendor-box-desktop__vendor-properties__warranty')]"));
                        //var sellerDeliveryType = sellerElement.FindElement(By.XPath("//div[contains(@class, 'VendorBox_vendor-box-desktop__vendor-properties__shipment')]"));

                        var sellerInfo = sellerElement.Text;
                        var sellerInfoList = sellerInfo.Split(new string[] { Environment.NewLine }, StringSplitOptions.None);
                        var productSeller = sellerInfoList[0].Trim();
                        var productWarranty = sellerInfoList[2].Trim();
                        var deliveryType = "";
                        long productPrice = 0;
                        int productPriceDiscountPercent = 0;
                        var productPriceUnit = "";
                        long productPriceWithDiscount = 0;

                        if (sellerInfoList[3].Contains("اکسپرس") || sellerInfoList[3].Contains("عادی"))
                        {
                            deliveryType = sellerInfoList[3].Trim();
                        }
                        if (sellerInfoList[5].Contains("اکسپرس") || sellerInfoList[5].Contains("عادی"))
                        {
                            deliveryType += " - " + sellerInfoList[5].Trim();
                        }

                        if (sellerInfo.Contains("%"))
                        {
                            if (deliveryType.Contains(" - "))
                            {
                                productPriceUnit = sellerInfoList[9].Trim();
                                productPriceDiscountPercent = int.Parse(sellerInfoList[7].Replace("%", "").Trim());
                                productPrice = long.Parse(sellerInfoList[10].Trim().Replace(",", ""));
                                productPriceWithDiscount = long.Parse(sellerInfoList[8].Trim().Replace(",", ""));
                            }
                            else
                            {
                                productPriceDiscountPercent = int.Parse(sellerInfoList[5].Replace("%", "").Trim());
                                productPriceUnit = sellerInfoList[7].Trim();
                                productPrice = long.Parse(sellerInfoList[8].Trim().Replace(",", ""));
                                productPriceWithDiscount = long.Parse(sellerInfoList[6].Trim().Replace(",", ""));
                            }
                        }
                        else
                        {
                            if (deliveryType.Contains(" - "))
                            {
                                productPriceUnit = sellerInfoList[8].Trim();
                                productPrice = long.Parse(sellerInfoList[7].Trim().Replace(",", ""));
                            }
                            else
                            {
                                productPriceUnit = sellerInfoList[6].Trim();
                                productPrice = long.Parse(sellerInfoList[5].Trim().Replace(",", ""));
                            }
                        }

                        product.Name = titles["fa"];
                        product.EnName = titles["en"];
                        product.Category = category;
                        product.Brand = brand;
                        product.Color = productColor;
                        product.Seller = sellerInfoList[0].Trim();
                        product.DeliveryType = deliveryType;
                        product.Warranty = sellerInfoList[2].Trim();
                        product.Price = productPrice;
                        product.PriceWithDiscount = productPriceWithDiscount;
                        product.PriceDiscountPercent = productPriceDiscountPercent;
                        product.PriceUnit = productPriceUnit;
                        product.Link = url;
                        product.IsInBox = (index == 1);
                        //if (index == 1)
                        //{
                        //    product.IsInBox = true;
                        //}
                        //else
                        //{
                        //    product.IsInBox = false;
                        //}

                        products.Add(product);
                        index++;
                    }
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

        private async Task<List<ProductShopViewModel>> GetDataApiAsync(string url, CrawlerOptions options)
        {
            List<ProductShopViewModel> products = new List<ProductShopViewModel>();

            url = url.UrlCorrection();
            if (!url.Contains(BaseUrl))
            {
                url = BaseUrl + url;
            }

            var lat = "35.7035288";
            var lng = "51.4288843";

            int cnt = 0;
            bool find = false;

            while (cnt <= options.RepeatCount)
            {
                cnt++;
                using HttpClient client = new HttpClient();
                try
                {
                    List<string> urlInfo = url.Split("/").ToList();
                    string? productId = urlInfo.FirstOrDefault(q => q.Contains("snp"));
                    if (productId != null)
                    {
                        productId = productId.Replace("snp-", "").Trim();
                        string apiUrl = $"https://apix.snappshop.ir/products/v2/{productId}?lat={lat}&lng={lng}";

                        var request = new HttpRequestMessage(HttpMethod.Get, apiUrl);

                        request.Headers.Add("x-origin", "https://snappshop.ir");
                        request.Headers.Add("origin", "https://snappshop.ir");
                        request.Headers.Add("priority", "u=1, i");
                        request.Headers.Add("referer", "https://snappshop.ir/");

                        var response = await client.SendAsync(request);
                        response.EnsureSuccessStatusCode();
                        var responseBody = await response.Content.ReadAsStringAsync();

                        find = true;

                        var model = JsonConvert.DeserializeObject<SnappShopModel>(responseBody);
                        if (model != null && model.Status)
                        {
                            var productData = model.Data;
                            
                            if (!productData.Id.IsNullOrEmpty())
                            {
                                var productAvailability = productData.Page.ExtraMeta.Where(q => q.Property.ToLower().Equals("product:availability")).FirstOrDefault();
                                if (productAvailability != null && productAvailability.Content.ToLower().Equals("in stock"))
                                {
                                    #region Title
                                    Dictionary<string, string> titles = new()
                                    {
                                        { "fa", productData.Content.TitleFa },
                                        { "en", productData.Content.TitleEn }
                                    };
                                    #endregion

                                    #region Category
                                    string category = productData.Categories.LastOrDefault() != null ? productData.Categories.LastOrDefault().Title : "";
                                    #endregion

                                    #region Sellers
                                    Dictionary<string, string> sellers = new();
                                    foreach (var vendor in productData.Vendors)
                                    {
                                        sellers.Add(vendor.Id, vendor.Title);
                                    }
                                    #endregion

                                    //#region Box
                                    //var Box = productData.DefaultVariant;
                                    //#endregion

                                    #region Warranties
                                    Dictionary<string, string> warranties = new();
                                    foreach (var warranty in productData.Warranties)
                                    {
                                        warranties.Add(warranty.Id, warranty.Name);
                                    }
                                    #endregion

                                    #region Brand
                                    string brand = "";
                                    if (productData.Brand != null)
                                    {
                                        brand = (productData.Brand.TitleEn.IsNullOrEmpty()) ?
                                                    productData.Brand.TitleFa.Trim() :
                                                    productData.Brand.TitleEn.Trim();
                                    }
                                    #endregion

                                    if (productData.ConfigurableAttribute.Count > 0)
                                    {
                                        foreach (var colorData in productData.ConfigurableAttribute)
                                        {
                                            #region Color
                                            string color = colorData.Value.Title;
                                            string colorId = colorData.Value.Id;
                                            #endregion

                                            var variant = productData.Variants.Where(q => q.AttributeIds.First().AttributeValueId == colorId).FirstOrDefault();
                                            if (variant != null && !variant.VariationId.IsNullOrEmpty())
                                            {
                                                int index = 1;
                                                foreach (var vendor in variant.Vendor)
                                                {
                                                    string seller = sellers[vendor.VendorId];
                                                    string warranty = warranties[vendor.WarrantyId];

                                                    #region DeliveryType
                                                    var deliveryType = "";
                                                    if (vendor.Shipment.Asap.Enabled)
                                                    {
                                                        deliveryType = "اکسپرس";
                                                    }
                                                    if (vendor.Shipment.Normal.Enabled)
                                                    {
                                                        deliveryType = (deliveryType != "") ? deliveryType + " - " : deliveryType;
                                                        deliveryType += "عادی";
                                                    }
                                                    #endregion

                                                    #region Price
                                                    string productPriceUnit = "تومان";
                                                    long productPrice = vendor.Price;
                                                    long productPriceWithDiscount = vendor.SpecialPrice;
                                                    int productPriceDiscountPercent = vendor.SpecialPricePercentDiscount;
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
                                                        IsInBox = (index == 1),
                                                        SellerLink = productData.Vendors.First(q => q.Id == vendor.VendorId).Href.Trim(),
                                                    };
                                                    products.Add(product);
                                                    index++;
                                                }
                                            }
                                        }
                                    }
                                    else if (productData.Variants.Count > 0)
                                    {
                                        #region Color
                                        string color = "بدون رنگ";
                                        #endregion

                                        var variants = productData.Variants;
                                        foreach (var variant in variants)
                                        {
                                            if (variant != null && !variant.VariationId.IsNullOrEmpty())
                                            {
                                                int index = 1;
                                                foreach (var vendor in variant.Vendor)
                                                {
                                                    string seller = sellers[vendor.VendorId];
                                                    string warranty = warranties[vendor.WarrantyId];

                                                    #region DeliveryType
                                                    var deliveryType = "";
                                                    if (vendor.Shipment.Asap.Enabled)
                                                    {
                                                        deliveryType = "اکسپرس";
                                                    }
                                                    if (vendor.Shipment.Normal.Enabled)
                                                    {
                                                        deliveryType = (deliveryType != "") ? deliveryType + " - " : deliveryType;
                                                        deliveryType += "عادی";
                                                    }
                                                    #endregion

                                                    #region Price
                                                    string productPriceUnit = "تومان";
                                                    long productPrice = vendor.Price;
                                                    long productPriceWithDiscount = vendor.SpecialPrice;
                                                    int productPriceDiscountPercent = vendor.SpecialPricePercentDiscount;
                                                    #endregion

                                                    ProductShopViewModel product = new ProductShopViewModel()
                                                    {
                                                        Name = titles["fa"],
                                                        EnName = titles["en"],
                                                        Category = category,
                                                        Color = color,
                                                        Seller = seller,
                                                        DeliveryType = deliveryType,
                                                        Warranty = warranty,
                                                        Price = productPrice,
                                                        PriceWithDiscount = productPriceWithDiscount,
                                                        PriceDiscountPercent = productPriceDiscountPercent,
                                                        PriceUnit = productPriceUnit,
                                                        Link = url,
                                                        IsInBox = (index == 1),
                                                        SellerLink = productData.Vendors.First(q => q.Id == vendor.VendorId).Href.Trim(),
                                                    };
                                                    products.Add(product);
                                                    index++;
                                                }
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
                        "established connection failed"
                    };
                    //if (!msg.ToLower().Contains("too many requests"))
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
                    if (!msg.ToLower().Contains("too many requests"))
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

        #region Old
        //private async Task<List<ProductShopViewModel>> GetDataApiAsync(string url, CrawlerOptions options)
        //{
        //    List<ProductShopViewModel> products = new List<ProductShopViewModel>();

        //    url = url.UrlCorrection();
        //    if (!url.Contains(BaseUrl))
        //    {
        //        url = BaseUrl + url;
        //    }

        //    var lat = "35.7035288";
        //    var lng = "51.4288843";

        //    using HttpClient client = new HttpClient();

        //    try
        //    {
        //        List<string> urlInfo = url.Split("/").ToList();
        //        string? productId = urlInfo.FirstOrDefault(q => q.Contains("snp"));
        //        if (productId != null)
        //        {
        //            productId = productId.Replace("snp-", "").Trim();
        //            string apiUrl = $"https://apix.snappshop.ir/products/v2/{productId}?lat={lat}&lng={lng}";

        //            var request = new HttpRequestMessage(HttpMethod.Get, apiUrl);
        //            var response = await client.SendAsync(request);
        //            response.EnsureSuccessStatusCode();
        //            var responseBody = await response.Content.ReadAsStringAsync();
        //            var model = JsonConvert.DeserializeObject<SnappShopModel>(responseBody);
        //            if (model != null && model.Status)
        //            {
        //                var productData = model.Data;
        //                if (productData.Page.StatusCode == 200)
        //                {
        //                    var productAvailability = productData.Page.ExtraMeta.Where(q => q.Property.ToLower().Equals("product:availability")).FirstOrDefault();
        //                    if (productAvailability != null && productAvailability.Content.ToLower().Equals("in stock"))
        //                    {
        //                        #region Title
        //                        Dictionary<string, string> titles = new()
        //                    {
        //                        { "fa", productData.Content.TitleFa },
        //                        { "en", productData.Content.TitleEn }
        //                    };
        //                        #endregion

        //                        #region Category
        //                        string category = productData.Categories.LastOrDefault() != null ? productData.Categories.LastOrDefault().Title : "";
        //                        #endregion

        //                        #region Sellers
        //                        Dictionary<string, string> sellers = new();
        //                        foreach (var vendor in productData.Vendors)
        //                        {
        //                            sellers.Add(vendor.Id, vendor.Title);
        //                        }
        //                        #endregion

        //                        #region Box
        //                        var Box = productData.DefaultVariant;
        //                        #endregion

        //                        #region Warranties
        //                        Dictionary<string, string> warranties = new();
        //                        foreach (var warranty in productData.Warranties)
        //                        {
        //                            warranties.Add(warranty.Id, warranty.Name);
        //                        }
        //                        #endregion

        //                        foreach (var colorData in productData.ConfigurableAttribute)
        //                        {
        //                            #region Color
        //                            string color = colorData.Value.Title;
        //                            string colorId = colorData.Value.Id;
        //                            #endregion

        //                            var variant = productData.Variants.Where(q => q.AttributeIds.First().AttributeValueId == colorId).FirstOrDefault();
        //                            if (variant != null && !variant.VariationId.IsNullOrEmpty())
        //                            {
        //                                int index = 1;
        //                                foreach (var vendor in variant.Vendor)
        //                                {
        //                                    string seller = sellers[vendor.VendorId];
        //                                    string warranty = warranties[vendor.WarrantyId];

        //                                    #region DeliveryType
        //                                    var deliveryType = "";
        //                                    if (vendor.Shipment.Asap.Enabled)
        //                                    {
        //                                        deliveryType = "اکسپرس";
        //                                    }
        //                                    if (vendor.Shipment.Normal.Enabled)
        //                                    {
        //                                        deliveryType = (deliveryType != "") ? deliveryType + " - " : deliveryType;
        //                                        deliveryType += "عادی";
        //                                    }
        //                                    #endregion

        //                                    #region Price
        //                                    string productPriceUnit = "تومان";
        //                                    long productPrice = vendor.Price;
        //                                    long productPriceWithDiscount = vendor.SpecialPrice;
        //                                    int productPriceDiscountPercent = vendor.SpecialPricePercentDiscount;
        //                                    #endregion

        //                                    ProductShopViewModel product = new ProductShopViewModel()
        //                                    {
        //                                        Name = titles["fa"],
        //                                        EnName = titles["en"],
        //                                        Category = category,
        //                                        Color = color,
        //                                        Seller = seller,
        //                                        DeliveryType = deliveryType,
        //                                        Warranty = warranty,
        //                                        Price = productPrice,
        //                                        PriceWithDiscount = productPriceWithDiscount,
        //                                        PriceDiscountPercent = productPriceDiscountPercent,
        //                                        PriceUnit = productPriceUnit,
        //                                        Link = url,
        //                                        IsInBox = (index == 1),
        //                                    };
        //                                    products.Add(product);
        //                                    index++;
        //                                }
        //                            }
        //                        }
        //                    }
        //                }
        //            }
        //        }
        //    }
        //    catch (HttpRequestException ex)
        //    {
        //        var msg = $"URL: {url} - Error: {ex.Message}";
        //        if (!msg.Contains("404"))
        //        {
        //            if (ex.InnerException != null && !string.IsNullOrEmpty(ex.InnerException.Message))
        //            {
        //                msg += ", Inner: " + ex.InnerException.Message;
        //            }
        //            Serilog.Log.Error($"{GetThis()}: {msg}");
        //        }
        //    }
        //    catch (Exception ex)
        //    {
        //        var msg = $"URL: {url} - Error: {ex.Message}";
        //        if (ex.InnerException != null && !string.IsNullOrEmpty(ex.InnerException.Message))
        //        {
        //            msg += ", Inner: " + ex.InnerException.Message;
        //        }
        //        Serilog.Log.Error($"{GetThis()}: {msg}");
        //    }
        //    finally
        //    {
        //        client.Dispose();
        //    }

        //    return products;
        //}
        #endregion
        #endregion

        #region Selenium Get Data Methods
        public async Task<List<ProductShopViewModel>> GetDataWithoutColorAsync(ChromeDriver driver)
        {
            List<ProductShopViewModel> products = new List<ProductShopViewModel>();
            try
            {
                #region Title
                var titles = GetName(driver);
                #endregion

                #region Category
                var category = GetCategory(driver);
                #endregion

                int index = 1;

                //Find Seller
                IReadOnlyCollection<IWebElement> sectionSelerElements;
                try
                {
                    var btnElement = driver.FindElement(By.XPath("//div[span[contains(text(), 'فروشنده دیگر')]]"));
                    //btnElement.Click();
                    IJavaScriptExecutor executor = (IJavaScriptExecutor)driver;
                    executor.ExecuteScript("arguments[0].click();", btnElement);
                    await Task.Delay(500);

                    sectionSelerElements = driver.FindElements(By.XPath("//div[contains(@class, 'VendorBox_vendor-box-desktop__container')]/section"));
                }
                catch
                {
                    sectionSelerElements = driver.FindElements(By.XPath("//div[contains(@class, 'VendorBox_vendor-box-desktop__container')]/section"));
                }

                foreach (var sellerElement in sectionSelerElements)
                {
                    ProductShopViewModel product = new ProductShopViewModel();

                    //var sellerTitle = sellerElement.FindElement(By.XPath("//div[contains(@class, 'SellerItem_seller__info')]//a"));
                    //var sellerWarranty = sellerElement.FindElement(By.XPath("//div[contains(@class, 'VendorBox_vendor-box-desktop__vendor-properties__warranty')]"));
                    //var sellerDeliveryType = sellerElement.FindElement(By.XPath("//div[contains(@class, 'VendorBox_vendor-box-desktop__vendor-properties__shipment')]"));

                    var sellerInfo = sellerElement.Text;
                    var sellerInfoList = sellerInfo.Split(new string[] { Environment.NewLine }, StringSplitOptions.None);
                    var productSeller = sellerInfoList[0].Trim();
                    var productWarranty = sellerInfoList[2].Trim();
                    var deliveryType = "";
                    long productPrice = 0;
                    int productPriceDiscountPercent = 0;
                    var productPriceUnit = "";
                    long productPriceWithDiscount = 0;

                    if (sellerInfoList[3].Contains("اکسپرس") || sellerInfoList[3].Contains("عادی"))
                    {
                        deliveryType = sellerInfoList[3].Trim();
                    }
                    if (sellerInfoList[5].Contains("اکسپرس") || sellerInfoList[5].Contains("عادی"))
                    {
                        deliveryType += " - " + sellerInfoList[5].Trim();
                    }

                    if (sellerInfo.Contains("%"))
                    {
                        if (deliveryType.Contains(" - "))
                        {
                            productPriceUnit = sellerInfoList[9].Trim();
                            productPriceDiscountPercent = int.Parse(sellerInfoList[7].Replace("%", "").Trim());
                            productPrice = long.Parse(sellerInfoList[10].Trim().Replace(",", ""));
                            productPriceWithDiscount = long.Parse(sellerInfoList[8].Trim().Replace(",", ""));
                        }
                        else
                        {
                            productPriceUnit = sellerInfoList[7].Trim();
                            productPrice = long.Parse(sellerInfoList[8].Trim().Replace(",", ""));
                            productPriceWithDiscount = long.Parse(sellerInfoList[6].Trim().Replace(",", ""));
                        }
                    }
                    else
                    {
                        if (deliveryType.Contains(" - "))
                        {
                            productPriceUnit = sellerInfoList[8].Trim();
                            productPrice = long.Parse(sellerInfoList[7].Trim().Replace(",", ""));

                        }
                        else
                        {
                            productPriceUnit = sellerInfoList[6].Trim();
                            productPrice = long.Parse(sellerInfoList[5].Trim().Replace(",", ""));
                        }
                    }

                    product.Name = titles["fa"];
                    product.EnName = titles["en"];
                    product.Category = category;
                    product.Color = "بدون رنگ";
                    product.Seller = sellerInfoList[0].Trim();
                    product.DeliveryType = deliveryType;
                    product.Warranty = sellerInfoList[2].Trim();
                    product.Price = productPrice;
                    product.PriceWithDiscount = productPriceWithDiscount;
                    product.PriceDiscountPercent = productPriceDiscountPercent;
                    product.PriceUnit = productPriceUnit;
                    if (index == 1)
                    {
                        product.IsInBox = true;
                    }
                    else
                    {
                        product.IsInBox = false;
                    }

                    products.Add(product);
                    index++;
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
            finally
            {
                driver.Quit();
            }
            return products;
        }

        private Dictionary<string, string> GetName(ChromeDriver driver)
        {
            Dictionary<string, string> result = new Dictionary<string, string>();
            try
            {
                var titleDivElement = driver.FindElement(By.CssSelector("div[class*='Titles_titles']"));
                var listTitle = titleDivElement.Text.Trim().Split("\r\n");
                if (listTitle != null)
                {
                    if (listTitle.Length > 0 && !String.IsNullOrEmpty(listTitle[0]))
                    {
                        result.Add("fa", listTitle[0]);
                    }
                    else
                    {
                        result.Add("fa", "");
                    }

                    if (listTitle.Length > 1 && !String.IsNullOrEmpty(listTitle[1]))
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
                Serilog.Log.Error($"{GetThis()}: {msg}");
            }
            return result;
        }

        private string GetCategory(ChromeDriver driver)
        {
            string result = "";
            try
            {
                //var element = driver.FindElement(By.CssSelector("a[class*='pl-s BreadCrumbSection_breadcrumb-section__link']"));
                //if (element != null)
                //{
                //    result = element.Text;
                //}
                var elemnts = driver.FindElements(By.XPath("//section[@id='pdp-breadcrumbs']/ul/li"));
                if (elemnts != null && elemnts.Count > 0)
                {
                    result = elemnts.Last().Text.Trim();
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

        private string GetWarranty(ChromeDriver driver)
        {
            string result = "";
            try
            {
                var element = driver.FindElement(By.CssSelector("div[class*='AvailableBuyBox_seller-warranty-shipment__icon']"));
                if (element != null)
                {
                    result = element.Text;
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
