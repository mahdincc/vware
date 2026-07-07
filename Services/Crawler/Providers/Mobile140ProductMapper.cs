using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.Json;
using Crawler.Clients;
using Domains.ViewModels;
using HtmlAgilityPack;

namespace Crawler.Providers
{
    public sealed class Mobile140ProductMapper
    {
        public const string SellerName = "Mobile140";
        public const string BaseStoreUrl = "https://mobile140.com";

        private const string ProductPathPrefix = "/product-single/";
        private const string DefaultDeliveryType = "\u0627\u0631\u0633\u0627\u0644";
        private static readonly string[] ColorAttributeTitles = { "\u0631\u0646\u06af", "color", "colour" };
        private static readonly string[] WarrantyAttributeTitles = { "\u06af\u0627\u0631\u0627\u0646\u062a\u06cc", "warranty", "guarantee", "garanti" };
        private static readonly JsonSerializerOptions DefaultJsonOptions = new()
        {
            PropertyNameCaseInsensitive = true
        };

        private readonly JsonSerializerOptions _jsonOptions;

        public Mobile140ProductMapper(JsonSerializerOptions? jsonOptions = null)
        {
            _jsonOptions = jsonOptions ?? DefaultJsonOptions;
        }

        public List<ProductShopViewModel> MapToProducts(Mobile140Product? product, string url, string slug)
        {
            var products = new List<ProductShopViewModel>();
            if (product?.Variants == null || product.Variants.Count == 0)
            {
                return products;
            }

            foreach (var variant in product.Variants)
            {
                var cashOption = SelectCashOption(variant);
                if (cashOption == null || !cashOption.Amount.HasValue)
                {
                    continue;
                }

                var priceOriginal = cashOption.Amount.Value;
                var rebateAmount = cashOption.Rebate?.Amount ?? 0;
                var priceWithDiscount = priceOriginal;
                var discountPercent = 0;

                if (rebateAmount > 0 && priceOriginal > 0)
                {
                    var discounted = priceOriginal - rebateAmount;
                    priceWithDiscount = discounted > 0 ? discounted : priceOriginal;
                    discountPercent = (int)Math.Round((double)rebateAmount * 100 / priceOriginal, MidpointRounding.AwayFromZero);
                }

                var colorAttribute = FindAttribute(variant.Attributes, ColorAttributeTitles);
                var warrantyAttribute = FindAttribute(variant.Attributes, WarrantyAttributeTitles);

                var color = NormalizeAttributeValue(colorAttribute);
                var warranty = NormalizeAttributeValue(warrantyAttribute);

                var isInStock = IsOptionInStock(cashOption);
                var status = isInStock ? "in-stock" : "out-of-stock";

                var name = !string.IsNullOrWhiteSpace(product.Title) ? product.Title.Trim() : slug;
                var enName = !string.IsNullOrWhiteSpace(product.EnTitle)
                    ? product.EnTitle.Trim()
                    : BuildFallbackEnName(product.Slug ?? slug);
                var category = product.Category?.Display ?? product.Category?.Name ?? string.Empty;
                var brand = product.Brand?.Display ?? product.Brand?.Name ?? string.Empty;

                products.Add(new ProductShopViewModel
                {
                    Link = url,
                    Name = name,
                    EnName = enName,
                    Category = category,
                    Brand = brand,
                    Warranty = string.IsNullOrWhiteSpace(warranty) ? null : warranty,
                    Guarantee = null,
                    PartNumber = null,
                    Status = status,
                    Seller = SellerName,
                    SellerLink = url,
                    DeliveryType = DefaultDeliveryType,
                    Color = string.IsNullOrWhiteSpace(color) ? string.Empty : color,
                    Price = priceOriginal,
                    PriceWithDiscount = priceWithDiscount,
                    PriceDiscountPercent = discountPercent,
                    PriceUnit = "IRT",
                    IsInBox = isInStock
                });
            }

            return products;
        }

        public bool TryParseProductFromNextData(string html, out Mobile140Product? product)
        {
            product = null;
            if (string.IsNullOrWhiteSpace(html))
            {
                return false;
            }

            var document = new HtmlDocument();
            document.LoadHtml(html);
            var node = document.DocumentNode.SelectSingleNode("//script[@id='__NEXT_DATA__']");
            if (node == null || string.IsNullOrWhiteSpace(node.InnerText))
            {
                return false;
            }

            try
            {
                using var jsonDoc = JsonDocument.Parse(node.InnerText);
                if (!TryGetProperty(jsonDoc.RootElement, "props", out var props) ||
                    !TryGetProperty(props, "pageProps", out var pageProps))
                {
                    return false;
                }

                if (!TryGetProperty(pageProps, "pageData", out var pageData) &&
                    !TryGetProperty(pageProps, "data", out pageData))
                {
                    return false;
                }

                product = JsonSerializer.Deserialize<Mobile140Product>(pageData.GetRawText(), _jsonOptions);
                return product != null;
            }
            catch
            {
                return false;
            }
        }

        public bool TryParseProductPreviewJson(string json, out Mobile140ProductPreviewResponse? response)
        {
            response = null;
            if (string.IsNullOrWhiteSpace(json))
            {
                return false;
            }

            try
            {
                response = JsonSerializer.Deserialize<Mobile140ProductPreviewResponse>(json, _jsonOptions);
                return response?.Data != null;
            }
            catch
            {
                return false;
            }
        }

        public static bool TryExtractSlug(string? url, out string? slug)
        {
            slug = null;
            if (string.IsNullOrWhiteSpace(url))
            {
                return false;
            }

            if (!Uri.TryCreate(url, UriKind.Absolute, out var uri))
            {
                if (!Uri.TryCreate($"{BaseStoreUrl.TrimEnd('/')}/{url.TrimStart('/')}", UriKind.Absolute, out uri))
                {
                    return false;
                }
            }

            var segments = uri.AbsolutePath.Split('/', StringSplitOptions.RemoveEmptyEntries);
            if (segments.Length == 0)
            {
                return false;
            }

            slug = segments[^1];
            return !string.IsNullOrWhiteSpace(slug);
        }

        public static string ResolveProductUrl(string? candidateUrl, string? slug)
        {
            if (!string.IsNullOrWhiteSpace(candidateUrl) && Uri.TryCreate(candidateUrl, UriKind.Absolute, out _))
            {
                return candidateUrl;
            }

            if (!string.IsNullOrWhiteSpace(slug))
            {
                return $"{BaseStoreUrl}{ProductPathPrefix}{slug}";
            }

            return candidateUrl ?? string.Empty;
        }

        private static Mobile140Option? SelectCashOption(Mobile140Variant variant)
        {
            if (variant.Options == null || variant.Options.Count == 0)
            {
                return null;
            }

            return variant.Options
                .Where(option => option != null && IsCashOption(option) && option.Amount.HasValue)
                .OrderBy(option => option.Amount!.Value)
                .FirstOrDefault();
        }

        private static bool IsCashOption(Mobile140Option option)
        {
            if (option.Type != null)
            {
                if (!string.IsNullOrWhiteSpace(option.Type.Name) &&
                    option.Type.Name.Equals("zarinplus", StringComparison.OrdinalIgnoreCase))
                {
                    return false;
                }

                return true;
            }

            if (option.TypeId.HasValue)
            {
                return option.TypeId.Value == 0;
            }

            return true;
        }

        private static bool IsOptionInStock(Mobile140Option option)
        {
            if (!string.IsNullOrWhiteSpace(option.Stock))
            {
                return string.Equals(option.Stock, "inStock", StringComparison.OrdinalIgnoreCase);
            }

            if (option.Exist.HasValue)
            {
                return option.Exist.Value;
            }

            if (!string.IsNullOrWhiteSpace(option.NotAvailable))
            {
                return false;
            }

            return option.IsShowPrice;
        }

        private static Mobile140Attribute? FindAttribute(IEnumerable<Mobile140Attribute>? attributes, IEnumerable<string> titles)
        {
            if (attributes == null)
            {
                return null;
            }

            foreach (var attribute in attributes)
            {
                if (attribute == null)
                {
                    continue;
                }

                var title = attribute.Title?.Trim();
                if (string.IsNullOrWhiteSpace(title))
                {
                    continue;
                }

                foreach (var expected in titles)
                {
                    if (title.Equals(expected, StringComparison.OrdinalIgnoreCase))
                    {
                        return attribute;
                    }
                }
            }

            return null;
        }

        private static string NormalizeAttributeValue(Mobile140Attribute? attribute)
        {
            if (attribute == null)
            {
                return string.Empty;
            }

            var display = attribute.Display?.Trim();
            if (!string.IsNullOrWhiteSpace(display))
            {
                return display;
            }

            var name = attribute.Name?.Trim();
            return string.IsNullOrWhiteSpace(name) ? string.Empty : name;
        }

        private static bool TryGetProperty(JsonElement element, string name, out JsonElement value)
        {
            if (element.ValueKind == JsonValueKind.Object)
            {
                if (element.TryGetProperty(name, out value))
                {
                    return true;
                }

                foreach (var property in element.EnumerateObject())
                {
                    if (property.Name.Equals(name, StringComparison.OrdinalIgnoreCase))
                    {
                        value = property.Value;
                        return true;
                    }
                }
            }

            value = default;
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
    }
}
