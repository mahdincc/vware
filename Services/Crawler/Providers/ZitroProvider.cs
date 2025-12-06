using System.Net.Http;
using System.Net.Http.Headers;
using Crawler.Base;
using Crawler.Helper;
using Crawler.Interfaces;
using Domains.Enums;
using Domains.Models.Crawler;
using Domains.ViewModels;
using GiliX.Common;
using HtmlAgilityPack;
using Newtonsoft.Json.Linq;
using Serilog;

namespace Crawler.Providers
{
    public class ZitroProvider : BaseProvider, IShopFactory
    {
        #region Fields and Variables
        private static readonly HttpClient HttpClient;

        static ZitroProvider()
        {
            HttpClient = new HttpClient();
            HttpClient.DefaultRequestHeaders.UserAgent.ParseAdd("Mozilla/5.0 (Windows NT 10.0; Win64; x64)");
            HttpClient.DefaultRequestHeaders.Accept.Add(new MediaTypeWithQualityHeaderValue("text/html"));
        }

        public string Name => Shop.Zitro.ToString();
        public ConsoleColor Color => ConsoleColor.Cyan;
        public string BaseUrl => "https://zitro.ir";
        public bool IsActive { get; set; }
        public CrawlerOptions? Options { get; set; }
        public string? Username => null;
        public string? Password => null;

        public ZitroProvider()
        {
        }

        public ZitroProvider(bool isActive, CrawlerOptions options)
        {
            IsActive = isActive;
            Options = options;
        }
        #endregion

        #region Main Methods
        public async Task<List<ProductShopViewModel>> GetDataAsync(string url)
        {
            var options = Options ?? new CrawlerOptions();
            return options.Method switch
            {
                CrawlerMethod.HtmlAgilityPack => await GetDataHtmlAgilityPackAsync(url),
                _ => await GetDataHtmlAgilityPackAsync(url)
            };
        }
        #endregion

        #region Helpers
        private string NormalizeUrl(string url)
        {
            if (string.IsNullOrWhiteSpace(url))
                return string.Empty;

            url = url.Trim();

            if (url.StartsWith("http://", StringComparison.OrdinalIgnoreCase) ||
                url.StartsWith("https://", StringComparison.OrdinalIgnoreCase))
                return url;

            if (!url.StartsWith("/"))
                url = "/" + url;

            return BaseUrl.TrimEnd('/') + url;
        }

        private async Task<List<ProductShopViewModel>> GetDataHtmlAgilityPackAsync(string url)
        {
            List<ProductShopViewModel> products = new();
            try
            {
                Log.Information("ZitroProvider: input url={InputUrl}", url);
                var normalizedUrl = NormalizeUrl(url);
                Log.Information("ZitroProvider: normalized url={NormalizedUrl}", normalizedUrl);
                var requestUrl = normalizedUrl;
                Log.Information("ZitroProvider: final request url={RequestUrl}", requestUrl);

                var response = await HttpClient.GetAsync(requestUrl);
                if (!response.IsSuccessStatusCode)
                {
                    Log.Error("{Method}: Unable to fetch Zitro page. StatusCode={Status}", GetThis(), response.StatusCode);
                    return products;
                }

                var html = await response.Content.ReadAsStringAsync();
                var doc = new HtmlDocument();
                doc.LoadHtml(html);

                var nextDataNode = doc.DocumentNode.SelectSingleNode("//script[@id='__NEXT_DATA__']");
                if (nextDataNode == null || string.IsNullOrWhiteSpace(nextDataNode.InnerText))
                {
                    Log.Error("{Method}: __NEXT_DATA__ payload not found for Zitro.", GetThis());
                    return products;
                }

                var json = JObject.Parse(nextDataNode.InnerText);
                var productToken = json["props"]?["pageProps"]?["data"]?["data"];
                if (productToken == null)
                {
                    Log.Error("{Method}: Product data not found in Zitro payload.", GetThis());
                    return products;
                }

                var productTitle = productToken.Value<string>("title") ?? string.Empty;
                var brand = productToken.Value<string>("brandName") ?? string.Empty;
                var category = productToken.Value<string>("categoryName") ?? string.Empty;
                var partNumber = productToken.Value<string>("code")?.Trim() ?? string.Empty;
                var slug = productToken.Value<string>("slug")?.Trim() ?? string.Empty;

                var properties = productToken["properties"] as JArray;
                if (properties != null && properties.Count > 0)
                {
                    foreach (var prop in properties)
                    {
                        var colorName = prop?["title"]?.ToString()?.Trim();
                        var colorValue = prop?["value"]?.ToString()?.Trim();
                        var priceProps = prop?["priceProperties"] as JArray;
                        if (priceProps == null)
                        {
                            continue;
                        }

                        foreach (var priceProp in priceProps)
                        {
                            var warranty = priceProp?["title"]?.ToString()?.Trim() ?? string.Empty;
                            var rawPrice = priceProp?["price"]?.Value<long?>() ?? 0;
                            var discount = priceProp?["discount"]?.Value<long?>() ?? 0;
                            var promotionPrice = priceProp?["promotionPrice"]?.Value<long?>() ?? 0;

                            long finalPrice;
                            if (promotionPrice > 0)
                            {
                                finalPrice = promotionPrice;
                            }
                            else if (discount > 0)
                            {
                                finalPrice = discount;
                            }
                            else
                            {
                                finalPrice = rawPrice;
                            }

                            var stock = priceProp?["stock"]?.Value<int?>() ?? 0;
                            var hasSaleAbility = priceProp?["hasSaleAbility"]?.Value<bool?>() ?? false;
                            var status = hasSaleAbility && stock > 0 ? "Available" : "Unavailable";
                            var discountPercent = rawPrice > 0 ? ToolsHelper.GetPercentage(rawPrice, finalPrice) : 0;

                            products.Add(new ProductShopViewModel
                            {
                                Link = url,
                                Name = productTitle,
                                EnName = slug,
                                Category = category,
                                Brand = brand,
                                Warranty = warranty,
                                Seller = Name,
                                SellerLink = BaseUrl,
                                DeliveryType = status,
                                Color = !string.IsNullOrWhiteSpace(colorName) ? colorName! : colorValue ?? string.Empty,
                                Price = finalPrice,
                                PriceWithDiscount = finalPrice,
                                PriceDiscountPercent = discountPercent,
                                PriceUnit = "IRR",
                                IsInBox = hasSaleAbility && stock > 0,
                                Status = status,
                                PartNumber = partNumber,
                                Guarantee = warranty
                            });
                        }
                    }
                }
                else
                {
                    var availabilityMeta = doc.DocumentNode.SelectSingleNode("//meta[@name='availability']")?.GetAttributeValue("content", "");
                    var status = string.Equals(availabilityMeta, "instock", StringComparison.OrdinalIgnoreCase) ? "Available" : "Unavailable";
                    var priceValue = doc.DocumentNode.SelectSingleNode("//meta[@name='product_price']")?.GetAttributeValue("content", "0");
                    long.TryParse(priceValue, out var price);

                    products.Add(new ProductShopViewModel
                    {
                        Link = url,
                        Name = productTitle,
                        EnName = slug,
                        Category = category,
                        Brand = brand,
                        Seller = Name,
                        SellerLink = BaseUrl,
                        DeliveryType = status,
                        Color = string.Empty,
                        Warranty = string.Empty,
                        Price = price,
                        PriceWithDiscount = price,
                        PriceDiscountPercent = 0,
                        PriceUnit = "IRR",
                        IsInBox = string.Equals(status, "Available", StringComparison.OrdinalIgnoreCase),
                        Status = status,
                        PartNumber = partNumber,
                        Guarantee = string.Empty
                    });
                }
            }
            catch (Exception ex)
            {
                var msg = ex.Message;
                if (ex.InnerException != null && !string.IsNullOrEmpty(ex.InnerException.Message))
                {
                    msg += $", Inner: {ex.InnerException.Message}";
                }
                Log.Error("{Method}: {Message}", GetThis(), msg);
            }

            Log.Information("ZitroProvider: parsed {Count} variants for {Url}", products.Count, url);
            foreach (var p in products)
            {
                Log.Information(
                    "ZitroProvider variant | Color={Color} | Warranty={Warranty} | Price={Price} | Status={Status} | PartNumber={PartNumber}",
                    p.Color,
                    p.Guarantee,
                    p.Price,
                    p.Status,
                    p.PartNumber
                );
            }

            return products;
        }
        #endregion
    }
}
