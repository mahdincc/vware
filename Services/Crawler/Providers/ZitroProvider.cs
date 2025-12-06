using System;
using System.Collections.Generic;
using System.Linq;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Threading.Tasks;
using Crawler.Base;
using Crawler.Helper;
using Crawler.Interfaces;
using Crawler.Models.Zitro;
using Domains.Enums;
using Domains.Models.Crawler;
using Domains.ViewModels;
using HtmlAgilityPack;
using Newtonsoft.Json;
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
            var result = await GetProductWithRowAsync(url);
            return result.Variants;
        }

        public async Task<ZitroProductParseResult> GetProductWithRowAsync(string url)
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

        private async Task<ZitroProductParseResult> GetDataHtmlAgilityPackAsync(string url)
        {
            var result = new ZitroProductParseResult();
            try
            {
                Log.Information("ZitroProvider: input url={InputUrl}", url);
                var normalizedUrl = NormalizeUrl(url);
                result.NormalizedUrl = normalizedUrl;
                Log.Information("ZitroProvider: normalized url={NormalizedUrl}", normalizedUrl);

                var response = await HttpClient.GetAsync(normalizedUrl);
                if (!response.IsSuccessStatusCode)
                {
                    var err = $"HTTP {(int)response.StatusCode}";
                    Log.Error("{Method}: Unable to fetch Zitro page. StatusCode={Status}", GetThis(), response.StatusCode);
                    result.Success = false;
                    result.ErrorMessage = err;
                    return result;
                }

                var html = await response.Content.ReadAsStringAsync();
                var doc = new HtmlDocument();
                doc.LoadHtml(html);

                var nextDataNode = doc.DocumentNode.SelectSingleNode("//script[@id='__NEXT_DATA__']");
                if (nextDataNode == null || string.IsNullOrWhiteSpace(nextDataNode.InnerText))
                {
                    var err = "Missing __NEXT_DATA__";
                    Log.Error("{Method}: __NEXT_DATA__ payload not found for Zitro.", GetThis());
                    result.Success = false;
                    result.ErrorMessage = err;
                    return result;
                }

                var rawNextData = nextDataNode.InnerText;
                var json = JObject.Parse(rawNextData);
                result.RawNextData = JsonConvert.SerializeObject(json, Formatting.None);

                var productToken = json["props"]?["pageProps"]?["data"]?["data"];
                var productId = ResolveProductId(json, normalizedUrl, productToken);

                if (productToken == null)
                {
                    var err = "Missing product data";
                    Log.Error("{Method}: Product data not found in Zitro payload.", GetThis());
                    result.Success = false;
                    result.ErrorMessage = err;
                    return result;
                }

                result.ProductId = productId ?? string.Empty;
                if (string.IsNullOrWhiteSpace(result.ProductId))
                {
                    var err = "Missing product id";
                    Log.Error("{Method}: ProductId is missing in Zitro payload.", GetThis());
                    result.Success = false;
                    result.ErrorMessage = err;
                    return result;
                }

                var flatAttributes = FlattenAttributes(productToken["attributes"] as JArray);
                result.Variants = ParseVariants(productToken, normalizedUrl, flatAttributes);

                result.ProductRows = BuildProductRows(productToken, normalizedUrl, result.ProductId ?? string.Empty, string.Empty, flatAttributes);

                if (result.ProductRows.Count == 0)
                {
                    result.Success = false;
                    result.ErrorMessage = string.IsNullOrWhiteSpace(result.ErrorMessage) ? "No variants parsed" : result.ErrorMessage;
                }
                else
                {
                    var errorFlags = result.ProductRows
                        .Select(r => r.ErrorFlag)
                        .Where(f => !string.IsNullOrWhiteSpace(f) && !string.Equals(f, "OK", StringComparison.OrdinalIgnoreCase))
                        .Distinct()
                        .ToList();

                    result.Success = true;
                    result.ErrorMessage = errorFlags.Count > 0 ? string.Join(" | ", errorFlags) : string.Empty;
                }

                Log.Information("ZitroProvider: parsed {Count} variants for {Url}", result.Variants.Count, url);
                foreach (var p in result.Variants)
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

                return result;
            }
            catch (Exception ex)
            {
                var msg = ex.Message;
                if (ex.InnerException != null && !string.IsNullOrEmpty(ex.InnerException.Message))
                {
                    msg += $", Inner: {ex.InnerException.Message}";
                }
                Log.Error("{Method}: {Message}", GetThis(), msg);
                result.Success = false;
                result.ErrorMessage = $"Parse error: {msg}";
                return result;
            }
        }

        private string? ResolveProductId(JObject json, string normalizedUrl, JToken? productToken)
        {
            var pageProps = json["props"]?["pageProps"];
            var primaryProductId = pageProps?["productId"]?.ToString();
            if (!string.IsNullOrWhiteSpace(primaryProductId))
            {
                return primaryProductId;
            }

            var dataProductId = pageProps?["data"]?["productId"]?.ToString();
            var dataDataId = pageProps?["data"]?["data"]?["id"]?.ToString() ?? productToken?["id"]?.ToString();
            var slugCandidate = ExtractSlugCandidate(json["query"]?["slug"]);
            var urlSegment = ExtractNumericSegmentFromUrl(normalizedUrl);

            Log.Warning(
                "ZitroProvider: falling back to resolve productId; url={Url}; pagePropsProductId={PagePropsProductId}; dataProductId={DataProductId}; dataDataId={DataDataId}; slugCandidate={SlugCandidate}; urlSegment={UrlSegment}",
                normalizedUrl,
                primaryProductId,
                dataProductId,
                dataDataId,
                slugCandidate,
                urlSegment);

            if (!string.IsNullOrWhiteSpace(dataProductId))
            {
                return dataProductId;
            }

            if (!string.IsNullOrWhiteSpace(dataDataId))
            {
                return dataDataId;
            }

            if (!string.IsNullOrWhiteSpace(slugCandidate))
            {
                return slugCandidate;
            }

            return urlSegment;
        }

        private static string? ExtractSlugCandidate(JToken? slugToken)
        {
            if (slugToken == null) return null;

            string? slugValue = slugToken.Type switch
            {
                JTokenType.Array => slugToken.FirstOrDefault()?.ToString(),
                JTokenType.String => slugToken.ToString(),
                _ => null
            };

            return IsAllDigits(slugValue) ? slugValue : null;
        }

        private static string? ExtractNumericSegmentFromUrl(string url)
        {
            if (string.IsNullOrWhiteSpace(url)) return null;

            if (Uri.TryCreate(url, UriKind.Absolute, out var uri))
            {
                var segment = uri.AbsolutePath.Split('/', StringSplitOptions.RemoveEmptyEntries)
                    .FirstOrDefault(IsAllDigits);
                if (!string.IsNullOrWhiteSpace(segment))
                {
                    return segment;
                }
            }

            var fallbackSegment = url.Split('/', StringSplitOptions.RemoveEmptyEntries)
                .FirstOrDefault(IsAllDigits);
            return fallbackSegment;
        }

        private static bool IsAllDigits(string? value)
        {
            return !string.IsNullOrWhiteSpace(value) && value.All(char.IsDigit);
        }

        private List<ProductShopViewModel> ParseVariants(JToken productToken, string sourceUrl, IEnumerable<JToken> flatAttributes)
        {
            var variants = new List<ProductShopViewModel>();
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

                        var purchasePrice = discount > 0 ? discount : rawPrice;
                        long finalPrice = promotionPrice > 0 ? promotionPrice : purchasePrice;
                        var stock = priceProp?["stock"]?.Value<int?>() ?? 0;
                        var hasSaleAbility = priceProp?["hasSaleAbility"]?.Value<bool?>() ?? false;
                        var status = hasSaleAbility && stock > 0 ? "Available" : "Unavailable";
                        var discountPercent = rawPrice > 0 ? ToolsHelper.GetPercentage(rawPrice, finalPrice) : 0;

                        var colorDisplay = !string.IsNullOrWhiteSpace(colorName) ? colorName! : colorValue ?? string.Empty;
                        Log.Information(
                            "Zitro variant | Color={Color} | Warranty={Warranty} | BasePrice={BasePrice} | DiscountPrice={DiscountPrice} | PromotionPrice={PromotionPrice} | FinalPrice={FinalPrice} | Status={Status} | PartNumber={PartNumber}",
                            colorDisplay,
                            warranty,
                            rawPrice,
                            discount,
                            promotionPrice,
                            finalPrice,
                            status,
                            partNumber
                        );

                        variants.Add(new ProductShopViewModel
                        {
                            Link = sourceUrl,
                            Name = productTitle,
                            EnName = slug,
                            Category = category,
                            Brand = brand,
                            Warranty = warranty,
                            Seller = Name,
                            SellerLink = BaseUrl,
                            DeliveryType = status,
                            Color = colorDisplay,
                            Price = purchasePrice,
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
                var availabilityMeta = productToken["availability"]?.ToString();
                var status = string.Equals(availabilityMeta, "instock", StringComparison.OrdinalIgnoreCase) ? "Available" : "Unavailable";
                var priceValue = productToken["price"]?.ToString();
                long.TryParse(priceValue, out var price);
                var purchasePrice = price;
                var finalPrice = price;

                variants.Add(new ProductShopViewModel
                {
                    Link = sourceUrl,
                    Name = productTitle,
                    EnName = slug,
                    Category = category,
                    Brand = brand,
                    Seller = Name,
                    SellerLink = BaseUrl,
                    DeliveryType = status,
                    Color = BuildColorFromAttributes(flatAttributes),
                    Warranty = string.Empty,
                    Price = purchasePrice,
                    PriceWithDiscount = finalPrice,
                    PriceDiscountPercent = 0,
                    PriceUnit = "IRR",
                    IsInBox = string.Equals(status, "Available", StringComparison.OrdinalIgnoreCase),
                    Status = status,
                    PartNumber = partNumber,
                    Guarantee = string.Empty
                });
            }

            return variants;
        }

        private List<ZitroProductRow> BuildProductRows(JToken productToken, string normalizedUrl, string productId, string sourceJson, IEnumerable<JToken> flatAttributes)
        {
            var rows = new List<ZitroProductRow>();
            var attributesRaw = JsonConvert.SerializeObject(productToken["attributes"] ?? new JArray(), Formatting.None);
            var featurePack = BuildFeaturePack(flatAttributes);
            var galleryJson = JsonConvert.SerializeObject(productToken["productImages"] ?? new JArray(), Formatting.None);
            var mainImage = GetMainImage(productToken);
            var crawledAt = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss");

            var properties = productToken["properties"] as JArray;
            if (properties != null && properties.Count > 0)
            {
                foreach (var prop in properties)
                {
                    var colorName = prop?["title"]?.ToString()?.Trim() ?? string.Empty;
                    var colorValue = prop?["value"]?.ToString()?.Trim() ?? string.Empty;
                    var priceProps = prop?["priceProperties"] as JArray;

                    if (priceProps != null && priceProps.Count > 0)
                    {
                        foreach (var priceProp in priceProps)
                        {
                            rows.Add(CreateRow(productToken, normalizedUrl, productId, sourceJson, attributesRaw, featurePack, galleryJson, mainImage, crawledAt, colorName, colorValue, priceProp, "OK"));
                        }
                    }
                    else
                    {
                        rows.Add(CreateRow(productToken, normalizedUrl, productId, sourceJson, attributesRaw, featurePack, galleryJson, mainImage, crawledAt, colorName, colorValue, null, "No priceProperties"));
                    }
                }
            }
            else
            {
                rows.Add(CreateRow(productToken, normalizedUrl, productId, sourceJson, attributesRaw, featurePack, galleryJson, mainImage, crawledAt, string.Empty, string.Empty, null, "No properties"));
            }

            return rows;
        }

        private ZitroProductRow CreateRow(
            JToken productToken,
            string normalizedUrl,
            string productId,
            string sourceJson,
            string attributesRaw,
            string featurePackJson,
            string galleryJson,
            string? mainImage,
            string crawledAt,
            string colorName,
            string colorValue,
            JToken? priceProp,
            string errorFlag)
        {
            var basePrice = priceProp?["price"]?.Value<long?>();
            var discountPrice = priceProp?["discount"]?.Value<long?>();
            var promotionPrice = priceProp?["promotionPrice"]?.Value<long?>();
            var finalPrice = CalculateFinalPrice(basePrice, discountPrice, promotionPrice);
            var status = BuildStatus(priceProp);

            return new ZitroProductRow
            {
                ZitroProductId = productId,
                ZitroProductCode = productToken.Value<string>("code") ?? string.Empty,
                ZitroSlug = productToken.Value<string>("slug") ?? string.Empty,
                ZitroCategoryId = productToken["categoryId"]?.ToString() ?? string.Empty,
                ZitroCategoryName = productToken.Value<string>("categoryName") ?? string.Empty,
                ZitroCategorySlug = productToken.Value<string>("categorySlug") ?? string.Empty,
                ZitroBrandId = productToken["brandId"]?.ToString() ?? string.Empty,
                ZitroBrandName = productToken.Value<string>("brandName") ?? string.Empty,
                ZitroBrandSlug = productToken.Value<string>("brandSlug") ?? string.Empty,
                ProductUrl = normalizedUrl,
                TitleFa = productToken.Value<string>("title") ?? string.Empty,
                ShortDescriptionFa = productToken.Value<string>("shortDescription") ?? string.Empty,
                DescriptionRaw = productToken.Value<string>("description") ?? string.Empty,
                MainImageUrl = mainImage ?? string.Empty,
                GalleryImagesJson = galleryJson,
                AttributesRawJson = attributesRaw,
                FeaturePackJson = featurePackJson,
                VariantId = priceProp?["id"]?.ToString() ?? string.Empty,
                VariantCode = priceProp?["code"]?.ToString() ?? string.Empty,
                ColorName = colorName,
                ColorValue = colorValue,
                WarrantyTitle = priceProp?["title"]?.ToString() ?? string.Empty,
                BasePrice = basePrice,
                DiscountPrice = discountPrice,
                PromotionPrice = promotionPrice,
                FinalPrice = finalPrice,
                InsuranceBasePrice = priceProp?["insuranceBasePrice"]?.Value<long?>(),
                InsurancePrice = priceProp?["insurancePrice"]?.Value<long?>(),
                MinBuy = priceProp?["minBuy"]?.Value<long?>(),
                MaxBuy = priceProp?["maxBuy"]?.Value<long?>(),
                Stock = priceProp?["stock"]?.Value<int?>(),
                HasSaleAbility = priceProp?["hasSaleAbility"]?.Value<bool?>(),
                IsActive = priceProp?["active"]?.Value<bool?>(),
                PromotionFrom = priceProp?["promotionFrom"]?.ToString() ?? priceProp?["bundleFromDate"]?.ToString() ?? string.Empty,
                PromotionTo = priceProp?["promotionTo"]?.ToString() ?? priceProp?["bundleToDate"]?.ToString() ?? string.Empty,
                Status = status,
                CrawledAt = crawledAt,
                SourceJson = string.Empty,
                CrawlingMethod = "NextJs __NEXT_DATA__",
                ErrorFlag = errorFlag
            };
        }

        private static string BuildStatus(JToken? priceProp)
        {
            if (priceProp == null) return "Unknown";

            var stock = priceProp["stock"]?.Value<int?>() ?? 0;
            var hasSaleAbility = priceProp["hasSaleAbility"]?.Value<bool?>() ?? false;
            var isActive = priceProp["active"]?.Value<bool?>() ?? false;

            if (hasSaleAbility && stock > 0) return "Available";
            if (isActive) return "Unavailable";
            return "Inactive";
        }

        private static long CalculateFinalPrice(long? basePrice, long? discountPrice, long? promotionPrice)
        {
            if (promotionPrice.HasValue && promotionPrice.Value > 0) return promotionPrice.Value;
            if (discountPrice.HasValue && discountPrice.Value > 0) return discountPrice.Value;
            if (basePrice.HasValue) return basePrice.Value;
            return 0;
        }

        private static string? GetMainImage(JToken productToken)
        {
            var images = productToken["productImages"] as JArray;
            var first = images?.FirstOrDefault();
            var imagesNode = first?["images"];
            var original = imagesNode?["original"]?["src"]?.ToString();
            if (!string.IsNullOrWhiteSpace(original)) return original;

            var large = imagesNode?["large"]?["src"]?.ToString();
            if (!string.IsNullOrWhiteSpace(large)) return large;

            var medium = imagesNode?["medium"]?["src"]?.ToString();
            return medium;
        }

        private static string BuildFeaturePack(IEnumerable<JToken> attributes)
        {
            if (attributes == null) return string.Empty;

            var featurePack = new JObject();

            AddFeature(attributes, featurePack, "InternalMemory", "Internal-memory");
            AddFeature(attributes, featurePack, "Ram", "RAM-memory");
            AddFeature(attributes, featurePack, "BatteryCapacity", "Battery-capacity");
            AddFeature(attributes, featurePack, "Chipset", "Chip");
            AddFeature(attributes, featurePack, "ProcessorModel", "Processor-model");
            AddFeature(attributes, featurePack, "ScreenSize", "Screen-size");
            AddFeature(attributes, featurePack, "MainCamera", "Main-camera-quality");
            AddFeature(attributes, featurePack, "SelfieCamera", "Selfie-camera-quality");
            AddFeature(attributes, featurePack, "DisplayType", "Display-type");
            AddFeature(attributes, featurePack, "DisplayResolution", "Display-resolution");
            AddFeature(attributes, featurePack, "OS", "Operating-system");
            AddFeature(attributes, featurePack, "InternetNetwork", "Internet-network");
            AddFeature(attributes, featurePack, "Weight", "Weight");
            AddFeature(attributes, featurePack, "Dimensions", "Dimensions");
            AddFeature(attributes, featurePack, "ReleaseDate", "Release-date");

            return featurePack.HasValues ? JsonConvert.SerializeObject(featurePack, Formatting.None) : string.Empty;
        }

        private static void AddFeature(IEnumerable<JToken> attributes, JObject featurePack, string key, string attributeName)
        {
            var value = GetAttributeFirstValue(attributes, attributeName);
            if (!string.IsNullOrWhiteSpace(value))
            {
                featurePack[key] = value;
            }
        }

        private static string BuildColorFromAttributes(IEnumerable<JToken> attributes)
        {
            var attr = attributes.FirstOrDefault(a =>
                string.Equals(a?["name"]?.ToString(), "Color", StringComparison.OrdinalIgnoreCase) ||
                (a?["title"]?.ToString()?.Contains("رنگبندی", StringComparison.OrdinalIgnoreCase) ?? false));

            var values = attr?["values"] as JArray;
            if (values == null) return string.Empty;

            var colors = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (var value in values)
            {
                var title = value?["title"]?.ToString()?.Trim();
                if (!string.IsNullOrWhiteSpace(title))
                {
                    colors.Add(title);
                }
            }

            return string.Join(" | ", colors);
        }

        private static string? GetAttributeFirstValue(IEnumerable<JToken> attributes, string attributeName)
        {
            var attr = attributes.FirstOrDefault(a =>
                string.Equals(a?["name"]?.ToString(), attributeName, StringComparison.OrdinalIgnoreCase));

            var values = attr?["values"] as JArray;
            var first = values?.FirstOrDefault();
            return first?["title"]?.ToString()?.Trim();
        }

        private static List<JToken> FlattenAttributes(JArray? attributeGroups)
        {
            var list = new List<JToken>();
            if (attributeGroups == null) return list;

            foreach (var group in attributeGroups)
            {
                var attrs = group?["attributes"] as JArray;
                if (attrs == null) continue;

                foreach (var attr in attrs)
                {
                    list.Add(attr);
                }
            }

            return list;
        }
        #endregion
    }
}
