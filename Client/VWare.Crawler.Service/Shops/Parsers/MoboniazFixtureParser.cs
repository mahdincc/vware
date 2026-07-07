using System;
using System.Collections.Generic;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using System.Web;
using Domains.Enums;
using Domains.ViewModels;
using HtmlAgilityPack;
using VWare.Crawler.Service.Domain;
using VWare.Crawler.Service.Interfaces;

namespace VWare.Crawler.Service.Shops
{
    public sealed class MoboniazFixtureParser : IShopPageParser
    {
        private static readonly Regex PriceDigitsRegex = new(@"[^\d]", RegexOptions.Compiled);

        public Shop Shop => Shop.Moboniaz;

        public Task<CrawlParseResult> ParseAsync(CrawlFetchResult fetchResult, CancellationToken cancellationToken)
        {
            var warnings = new List<string>();

            if (string.IsNullOrWhiteSpace(fetchResult.RawContent))
            {
                warnings.Add("empty-html");
                return Task.FromResult(new CrawlParseResult
                {
                    FetchResult = fetchResult,
                    Products = new List<ProductShopViewModel>(),
                    Warnings = warnings,
                    IsSuccess = false
                });
            }

            var document = new HtmlDocument();
            document.LoadHtml(fetchResult.RawContent);

            var products = new List<ProductShopViewModel>();

            var title = ExtractTitle(document);
            var variations = ExtractProductVariations(document);

            if (variations.Count > 0)
            {
                foreach (var variant in variations)
                {
                    var product = CreateProductFromVariation(fetchResult.Target.Url, title, variant, warnings);
                    if (product != null)
                    {
                        products.Add(product);
                    }
                }
            }
            else
            {
                var product = CreateSimpleProduct(document, fetchResult.Target.Url, title, warnings);
                if (product != null)
                {
                    products.Add(product);
                }
            }

            return Task.FromResult(new CrawlParseResult
            {
                FetchResult = fetchResult,
                Products = products,
                Warnings = warnings,
                IsSuccess = products.Count > 0
            });
        }

        private static string? ExtractTitle(HtmlDocument document)
        {
            var h1 = document.DocumentNode.SelectSingleNode("//div[contains(@class,'ma-woocommerce-product-title')]//h1")
                  ?? document.DocumentNode.SelectSingleNode("//h1");

            if (h1 != null && !string.IsNullOrWhiteSpace(h1.InnerText))
            {
                return HttpUtility.HtmlDecode(h1.InnerText.Trim());
            }

            var ogTitle = document.DocumentNode.SelectSingleNode("//meta[@property='og:title']");
            if (ogTitle != null)
            {
                var content = ogTitle.GetAttributeValue("content", null);
                if (!string.IsNullOrWhiteSpace(content))
                {
                    var idx = content.IndexOf(" - موبونیاز", StringComparison.Ordinal);
                    return idx > 0 ? content.Substring(0, idx).Trim() : content.Trim();
                }
            }

            return null;
        }

        private static List<JsonElement> ExtractProductVariations(HtmlDocument document)
        {
            var variations = new List<JsonElement>();

            var form = document.DocumentNode.SelectSingleNode("//form[contains(@class,'variations_form')]");
            if (form == null) return variations;

            var variationsJson = form.GetAttributeValue("data-product_variations", null);
            if (string.IsNullOrWhiteSpace(variationsJson)) return variations;

            variationsJson = HttpUtility.HtmlDecode(variationsJson);

            try
            {
                using var doc = JsonDocument.Parse(variationsJson);
                foreach (var element in doc.RootElement.EnumerateArray())
                {
                    variations.Add(element.Clone());
                }
            }
            catch
            {
                // Ignore parse errors
            }

            return variations;
        }

        private static ProductShopViewModel? CreateProductFromVariation(
            string url,
            string? title,
            JsonElement variation,
            List<string> warnings)
        {
            long price = 0;
            if (variation.TryGetProperty("display_price", out var priceElem))
            {
                if (priceElem.ValueKind == JsonValueKind.Number)
                {
                    price = priceElem.GetInt64();
                }
            }

            bool inStock = false;
            if (variation.TryGetProperty("is_in_stock", out var stockElem))
            {
                if (stockElem.ValueKind == JsonValueKind.True || stockElem.ValueKind == JsonValueKind.False)
                {
                    inStock = stockElem.GetBoolean();
                }
            }

            string? color = null;
            string? warranty = null;

            if (variation.TryGetProperty("attributes", out var attrs) && attrs.ValueKind == JsonValueKind.Object)
            {
                foreach (var prop in attrs.EnumerateObject())
                {
                    var decodedName = HttpUtility.UrlDecode(prop.Name);

                    if (color == null &&
                        (decodedName.Contains("رنگ", StringComparison.OrdinalIgnoreCase) ||
                         prop.Name.Contains("color", StringComparison.OrdinalIgnoreCase)))
                    {
                        var rawValue = prop.Value.GetString();
                        if (!string.IsNullOrEmpty(rawValue))
                        {
                            color = HttpUtility.UrlDecode(rawValue);
                        }
                    }

                    if (warranty == null &&
                        (prop.Name.Contains("guarantee", StringComparison.OrdinalIgnoreCase) ||
                         decodedName.Contains("گارانتی", StringComparison.OrdinalIgnoreCase)))
                    {
                        var rawValue = prop.Value.GetString();
                        if (!string.IsNullOrEmpty(rawValue))
                        {
                            warranty = HttpUtility.UrlDecode(rawValue);
                        }
                    }
                }
            }

            int? variationId = null;
            if (variation.TryGetProperty("variation_id", out var vidElem) && vidElem.ValueKind == JsonValueKind.Number)
            {
                variationId = vidElem.GetInt32();
            }

            if (price == 0)
            {
                warnings.Add("price-missing");
            }

            return new ProductShopViewModel
            {
                Link = url,
                Name = title ?? url,
                EnName = null,
                Category = string.Empty,
                Brand = string.Empty,
                Warranty = warranty,
                Guarantee = warranty,
                PartNumber = variationId?.ToString(),
                Status = inStock ? "in-stock" : "out-of-stock",
                Seller = "Moboniaz",
                SellerLink = "https://moboniaz.com",
                DeliveryType = string.Empty,
                Color = color ?? string.Empty,
                Price = price / 10,
                PriceWithDiscount = 0,
                PriceDiscountPercent = 0,
                PriceUnit = "IRT",
                IsInBox = false
            };
        }

        private static ProductShopViewModel? CreateSimpleProduct(
            HtmlDocument document,
            string url,
            string? title,
            List<string> warnings)
        {
            var priceNode = document.DocumentNode.SelectSingleNode("//p[contains(@class,'price')]//ins//bdi")
                         ?? document.DocumentNode.SelectSingleNode("//p[contains(@class,'price')]//bdi");

            long price = 0;
            if (priceNode != null)
            {
                var priceText = priceNode.InnerText;
                priceText = PriceDigitsRegex.Replace(priceText, "");
                if (long.TryParse(priceText, out var parsedPrice))
                {
                    price = parsedPrice;
                }
            }

            var inStockMeta = document.DocumentNode.SelectSingleNode("//meta[@property='product:availability']");
            bool inStock = inStockMeta?.GetAttributeValue("content", "")
                .Equals("instock", StringComparison.OrdinalIgnoreCase) == true;

            if (price == 0)
            {
                warnings.Add("price-missing");
            }

            return new ProductShopViewModel
            {
                Link = url,
                Name = title ?? url,
                EnName = null,
                Category = string.Empty,
                Brand = string.Empty,
                Warranty = null,
                Guarantee = null,
                PartNumber = null,
                Status = inStock ? "in-stock" : "out-of-stock",
                Seller = "Moboniaz",
                SellerLink = "https://moboniaz.com",
                DeliveryType = string.Empty,
                Color = string.Empty,
                Price = price / 10,
                PriceWithDiscount = 0,
                PriceDiscountPercent = 0,
                PriceUnit = "IRT",
                IsInBox = false
            };
        }
    }
}
