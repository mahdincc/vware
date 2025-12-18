using System;
using System.Collections.Generic;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using Domains.Enums;
using Domains.ViewModels;
using HtmlAgilityPack;
using VWare.Crawler.Service.Domain;
using VWare.Crawler.Service.Interfaces;

namespace VWare.Crawler.Service.Parsers
{
    public sealed class SnappShopFixtureParser : IShopPageParser
    {
        public Shop Shop => Shop.SnappShop;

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

            var nextData = ExtractNextData(document);
            var title = ExtractTitle(document, nextData);
            var brand = FindFirstString(nextData, "brand", "brandName", "brand_name");
            var sku = FindFirstString(nextData, "sku", "mpn", "productId", "id");
            var price = FindFirstNumber(nextData, "price", "finalPrice", "specialPrice", "sellingPrice", "buyPrice");
            var available = FindFirstBool(nextData, "available", "isAvailable", "inStock");

            if (price == null)
            {
                warnings.Add("price-missing");
            }

            var product = new ProductShopViewModel
            {
                Link = fetchResult.Target.Url,
                Name = title ?? fetchResult.Target.Url,
                EnName = null,
                Category = string.Empty,
                Brand = brand ?? string.Empty,
                Warranty = null,
                Guarantee = null,
                PartNumber = sku,
                Status = available.HasValue ? (available.Value ? "in-stock" : "out-of-stock") : null,
                Seller = "SnappShop",
                SellerLink = "https://snappshop.ir",
                DeliveryType = string.Empty,
                Color = string.Empty,
                Price = price.HasValue ? (long)price.Value : 0,
                PriceWithDiscount = 0,
                PriceDiscountPercent = 0,
                PriceUnit = price.HasValue ? "IRT" : null,
                IsInBox = false
            };

            var products = new List<ProductShopViewModel> { product };

            return Task.FromResult(new CrawlParseResult
            {
                FetchResult = fetchResult,
                Products = products,
                Warnings = warnings,
                IsSuccess = true
            });
        }

        private static JsonElement? ExtractNextData(HtmlDocument document)
        {
            var node = document.DocumentNode.SelectSingleNode("//script[@id='__NEXT_DATA__']");
            if (node == null)
            {
                return null;
            }

            var json = node.InnerText;
            if (string.IsNullOrWhiteSpace(json))
            {
                return null;
            }

            try
            {
                using var doc = JsonDocument.Parse(json);
                return doc.RootElement.Clone();
            }
            catch
            {
                return null;
            }
        }

        private static string? ExtractTitle(HtmlDocument document, JsonElement? nextData)
        {
            var title = FindFirstString(nextData, "title", "name", "titleFa", "title_fa", "titleEn", "title_en");
            if (!string.IsNullOrWhiteSpace(title))
            {
                return title.Trim();
            }

            var h1 = document.DocumentNode.SelectSingleNode("//h1");
            if (h1 != null && !string.IsNullOrWhiteSpace(h1.InnerText))
            {
                return h1.InnerText.Trim();
            }

            var headTitle = document.DocumentNode.SelectSingleNode("//title");
            return headTitle?.InnerText?.Trim();
        }

        private static string? FindFirstString(JsonElement? element, params string[] propertyNames)
        {
            if (element == null)
            {
                return null;
            }

            foreach (var name in propertyNames)
            {
                if (TryFindProperty(element.Value, name, out var value) && value.ValueKind == JsonValueKind.String)
                {
                    return value.GetString();
                }
            }

            return null;
        }

        private static decimal? FindFirstNumber(JsonElement? element, params string[] propertyNames)
        {
            if (element == null)
            {
                return null;
            }

            foreach (var name in propertyNames)
            {
                if (TryFindProperty(element.Value, name, out var value))
                {
                    if (value.ValueKind == JsonValueKind.Number && value.TryGetDecimal(out var number))
                    {
                        return number;
                    }

                    if (value.ValueKind == JsonValueKind.String && decimal.TryParse(value.GetString(), out var parsed))
                    {
                        return parsed;
                    }
                }
            }

            return null;
        }

        private static bool? FindFirstBool(JsonElement? element, params string[] propertyNames)
        {
            if (element == null)
            {
                return null;
            }

            foreach (var name in propertyNames)
            {
                if (TryFindProperty(element.Value, name, out var value))
                {
                    if (value.ValueKind == JsonValueKind.True)
                    {
                        return true;
                    }

                    if (value.ValueKind == JsonValueKind.False)
                    {
                        return false;
                    }

                    if (value.ValueKind == JsonValueKind.String && bool.TryParse(value.GetString(), out var parsed))
                    {
                        return parsed;
                    }
                }
            }

            return null;
        }

        private static bool TryFindProperty(JsonElement element, string propertyName, out JsonElement value)
        {
            if (element.ValueKind == JsonValueKind.Object)
            {
                foreach (var property in element.EnumerateObject())
                {
                    if (string.Equals(property.Name, propertyName, StringComparison.OrdinalIgnoreCase))
                    {
                        value = property.Value;
                        return true;
                    }

                    if (TryFindProperty(property.Value, propertyName, out value))
                    {
                        return true;
                    }
                }
            }
            else if (element.ValueKind == JsonValueKind.Array)
            {
                foreach (var item in element.EnumerateArray())
                {
                    if (TryFindProperty(item, propertyName, out value))
                    {
                        return true;
                    }
                }
            }

            value = default;
            return false;
        }
    }
}
