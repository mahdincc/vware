# Moboniaz Supplier Crawler Provider Implementation Plan

## Overview

This plan details the implementation of a new supplier crawler provider for **Moboniaz** (moboniaz.com), a WooCommerce-based e-commerce store selling mobile accessories, smartwatches, and electronics.

---

## Phase 1: Shop Enum & Configuration

### 1.1 Add Shop Enum Value

**File:** `Domains/Domains/Enums/Shop.cs`

Add `Moboniaz` to the Shop enum after the last entry (Kalatik = 24):

```csharp
Moboniaz = 25,
```

### 1.2 Add Shop Configuration

**File:** `appsettings.json` under `Settings.Calculator`

```json
"Moboniaz": {
  "IsActive": true,
  "Method": "HtmlAgilityPack",
  "ShowChrome": false,
  "NumberCrawlAttempts": 5,
  "TaskDelay": 0.8,
  "BatchSizeForRunTasks": 8
}
```

**Rationale:** HtmlAgilityPack method is suitable because Moboniaz uses server-rendered WooCommerce HTML with product variations embedded in `data-product_variations` JSON attribute.

### 1.3 Add Column Index Mapping

**File:** `appsettings.json` under `Settings.GoogleSheet.ColumnIndex`

```json
"MoboniazLink": <next-available-column>,
"MoboniazColor": <next-available-column + 1>
```

---

## Phase 2: Parser Implementation

### 2.1 Create MoboniazFixtureParser

**File:** `Client/VWare.Crawler.Service/Shops/Parsers/MoboniazFixtureParser.cs`

```csharp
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

namespace VWare.Crawler.Service.Shops.Parsers
{
    public sealed class MoboniazFixtureParser : IShopPageParser
    {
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

            // Extract title from h1 or meta
            var title = ExtractTitle(document);

            // Try to extract variations from data-product_variations
            var variations = ExtractProductVariations(document);

            if (variations.Count > 0)
            {
                // Variable product with variants
                foreach (var variant in variations)
                {
                    products.Add(CreateProductFromVariation(
                        fetchResult.Target.Url,
                        title,
                        variant,
                        warnings));
                }
            }
            else
            {
                // Simple product - extract price from HTML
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
            // Try h1.ma-woocommerce-product-title first
            var h1 = document.DocumentNode.SelectSingleNode("//div[contains(@class,'ma-woocommerce-product-title')]//h1")
                  ?? document.DocumentNode.SelectSingleNode("//h1");

            if (h1 != null && !string.IsNullOrWhiteSpace(h1.InnerText))
            {
                return HttpUtility.HtmlDecode(h1.InnerText.Trim());
            }

            // Fallback to meta og:title
            var ogTitle = document.DocumentNode.SelectSingleNode("//meta[@property='og:title']");
            if (ogTitle != null)
            {
                var content = ogTitle.GetAttributeValue("content", null);
                if (!string.IsNullOrWhiteSpace(content))
                {
                    // Remove " - موبونیاز" suffix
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

            // HTML decode the JSON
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

        private static ProductShopViewModel CreateProductFromVariation(
            string url,
            string? title,
            JsonElement variation,
            List<string> warnings)
        {
            // Extract price (in Rials)
            long price = 0;
            if (variation.TryGetProperty("display_price", out var priceElem))
            {
                price = priceElem.GetInt64();
            }

            // Extract stock status
            bool inStock = false;
            if (variation.TryGetProperty("is_in_stock", out var stockElem))
            {
                inStock = stockElem.GetBoolean();
            }

            // Extract color from attributes
            string? color = null;
            if (variation.TryGetProperty("attributes", out var attrs))
            {
                foreach (var prop in attrs.EnumerateObject())
                {
                    if (prop.Name.Contains("رنگ", StringComparison.OrdinalIgnoreCase) ||
                        prop.Name.Contains("color", StringComparison.OrdinalIgnoreCase))
                    {
                        color = HttpUtility.UrlDecode(prop.Value.GetString());
                        break;
                    }
                }
            }

            // Extract guarantee/warranty
            string? warranty = null;
            if (variation.TryGetProperty("attributes", out attrs))
            {
                foreach (var prop in attrs.EnumerateObject())
                {
                    if (prop.Name.Contains("guarantee", StringComparison.OrdinalIgnoreCase) ||
                        prop.Name.Contains("گارانتی", StringComparison.OrdinalIgnoreCase))
                    {
                        warranty = HttpUtility.UrlDecode(prop.Value.GetString());
                        break;
                    }
                }
            }

            // Extract variation_id
            int? variationId = null;
            if (variation.TryGetProperty("variation_id", out var vidElem))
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
                Price = price / 10, // Convert Rials to Tomans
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
            // Extract price from span.price
            var priceNode = document.DocumentNode.SelectSingleNode("//p[contains(@class,'price')]//ins//bdi")
                         ?? document.DocumentNode.SelectSingleNode("//p[contains(@class,'price')]//bdi");

            long price = 0;
            if (priceNode != null)
            {
                var priceText = priceNode.InnerText;
                // Remove non-digits
                priceText = Regex.Replace(priceText, @"[^\d]", "");
                if (long.TryParse(priceText, out var parsedPrice))
                {
                    price = parsedPrice;
                }
            }

            // Check stock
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
                Price = price / 10, // Convert Rials to Tomans
                PriceWithDiscount = 0,
                PriceDiscountPercent = 0,
                PriceUnit = "IRT",
                IsInBox = false
            };
        }
    }
}
```

### 2.2 Register Parser in DI

**File:** `Client/VWare.Crawler.Service/Program.cs`

Add to the parser registration section:

```csharp
services.AddSingleton<IShopPageParser, MoboniazFixtureParser>();
```

Also update the Lab's `Program.cs` in `Test/VWare.Crawler.Lab/` to include the new parser.

---

## Phase 3: Sitemap Integration for Link Matcher Service

### 3.1 Add Moboniaz Configuration to SitemapCrawler

**File:** `Client/VWare.Crawler.Service/Core/AI/Indexing/SitemapCrawler.cs`

Add to `ShopConfigs` dictionary:

```csharp
["Moboniaz"] = new SitemapConfig
{
    BaseUrl = "https://moboniaz.com",
    SitemapUrls = new[] { "https://moboniaz.com/sitemap_index.xml" },
    ProductUrlPattern = @"moboniaz\.com/product/[^/]+/?$",
    Category = "Mobile"
},
```

### 3.2 Add Moboniaz to ClaudeLinkMatcher

**File:** `Client/VWare.Crawler.Service/Core/AI/ClaudeLinkMatcher.cs`

Add to `ShopSearchPatterns` dictionary:

```csharp
{ Shop.Moboniaz, "https://moboniaz.com/?s={0}&post_type=product" },
```

Add category browse URLs if applicable:

```csharp
{ (Shop.Moboniaz, "Smartwatch"), "https://moboniaz.com/product-category/smart-watch/?s={0}" },
{ (Shop.Moboniaz, "PowerBank"), "https://moboniaz.com/product-category/electronic-devices/power-bank/?s={0}" },
```

### 3.3 Create MoboniazSitemapReferenceIndexer (Optional)

If deep sitemap indexing is needed, create a new indexer similar to `Mobile140SitemapReferenceIndexer`:

**File:** `Client/VWare.Crawler.Service/Core/AI/Indexing/MoboniazSitemapReferenceIndexer.cs`

This would:
- Parse URLs from sitemap
- Extract brand/model/category from URL slugs
- Build searchable index for fast candidate lookup

---

## Phase 4: Organize Existing Sitemap Fixtures

### 4.1 Current Sitemap Files

The following sitemap files already exist in `Test/VWare.Crawler.Lab/Fixtures/moboniaz/sitemap/`:

| File | Description |
|------|-------------|
| `products Sitemap.xml` | Main product URLs sitemap |
| `brand Sitemap.xml` | Brand pages sitemap |
| `cat Sitemap.xml` | Category pages sitemap |
| `XML Sitemap.xml` | Blog/pages sitemap |
| `XML Sitemap2.xml` | Additional pages sitemap |

### 4.2 Convert to Link Matcher Format

Create a text file with product URLs for link matcher:

**File:** `Test/VWare.Crawler.Lab/Fixtures/moboniaz/sitemap/moboniaz-products.txt`

Extract all product URLs from `products Sitemap.xml`:
- One URL per line
- Filter only `/product/` URLs
- Remove non-product URLs

Example format:
```
https://moboniaz.com/product/xiaomi-11-lite-ne-5g/
https://moboniaz.com/product/xiaomi-poco-m4-pro-5g/
https://moboniaz.com/product/xiaomi-poco-c31/
...
```

---

## Phase 5: Testing

### 5.1 Fixture-Based Testing

```bash
cd Test/VWare.Crawler.Lab
dotnet run -- --source Fixtures --shop Moboniaz --max 10
```

### 5.2 Single Product Test

```bash
cd Client/VWare.Crawler.Service
dotnet run -- --source Live --shop Moboniaz --max 1 --useDb false
```

### 5.3 Golden File Comparison

```bash
dotnet run -- --shop Moboniaz --source Fixtures --golden golden/moboniaz.jsonl --compareShape
```

---

## Phase 6: Files to Create/Modify Summary

### New Files:
1. `Client/VWare.Crawler.Service/Shops/Parsers/MoboniazFixtureParser.cs`
2. `Test/VWare.Crawler.Lab/Fixtures/moboniaz/sitemap/moboniaz-products.txt`
3. *(Optional)* `Client/VWare.Crawler.Service/Core/AI/Indexing/MoboniazSitemapReferenceIndexer.cs`

### Modified Files:
1. `Domains/Domains/Enums/Shop.cs` - Add `Moboniaz = 25`
2. `appsettings.json` - Add Moboniaz configuration
3. `Client/VWare.Crawler.Service/Program.cs` - Register parser
4. `Test/VWare.Crawler.Lab/Program.cs` - Register parser
5. `Client/VWare.Crawler.Service/Core/AI/Indexing/SitemapCrawler.cs` - Add config
6. `Client/VWare.Crawler.Service/Core/AI/ClaudeLinkMatcher.cs` - Add search patterns

---

## Moboniaz Website Analysis

### Product Page Structure

| Element | Selector/Source |
|---------|-----------------|
| Title | `//h1` or `meta[property='og:title']` |
| Price | `data-product_variations` JSON → `display_price` |
| Stock | `data-product_variations` JSON → `is_in_stock` |
| Color | `data-product_variations` JSON → `attributes.attribute_pa_رنگ` |
| Warranty | `data-product_variations` JSON → `attributes.attribute_pa_guarantee` |
| SKU | `data-product_variations` JSON → `variation_id` |

### Price Format
- Prices are in **Rials** (ریال)
- Format: `165000000` (165,000,000 Rials = 16,500,000 Tomans)
- Convert to Tomans by dividing by 10

### URL Pattern
- Product URLs: `https://moboniaz.com/product/{slug}/`
- Category URLs: `https://moboniaz.com/product-category/{category}/`

### Categories
- Smart Watches: `smart-watch`
- Power Banks: `electronic-devices/power-bank`
- Mobile Accessories: Various sub-categories

---

## Implementation Order

1. **Phase 1** - Add Shop enum and configuration
2. **Phase 2** - Implement parser and register in DI
3. **Phase 3** - Add sitemap and link matcher integration
4. **Phase 4** - Organize sitemap fixtures
5. **Phase 5** - Test with fixtures and live

---

## Notes

- Moboniaz uses WooCommerce with variation swatches plugin
- Product variations contain all pricing/stock data in JSON
- Persian color names need URL decoding (e.g., `%d8%ae%d8%a7%da%a9%d8%b3%d8%aa%d8%b1%db%8c` → خاکستری)
- Warranty options: "اصالت و سلامت فیزیکی" (Physical authenticity) or "شش ماه تعویض" (6 months exchange)
