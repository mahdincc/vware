using System;
using System.IO;
using System.Linq;
using Crawler.Providers;
using Xunit;

namespace Crawler.Tests
{
    public class GooshiOnlineProviderTests
    {
        [Fact]
        public void ParseVariantOptionsWithDiscount_ShouldUseFinalPriceAndComparePrice()
        {
            var path = FindFixturePath("Liberty 4 Pro");
            var html = LoadHtml(path);
            var provider = new GooshiOnlineProvider();

            var result = provider.ParseHtml("https://gooshi.online/product/liberty-4-pro", html);

            Assert.Equal(GooshiOnlinePriceSource.VariantOptions, result.PriceSource);
            Assert.Equal(2, result.Variants.Count);
            var variant = result.Variants.Single(v => v.Price == 8_144_400);
            Assert.Equal(8_500_000, variant.ComparePrice);
            Assert.True(variant.InStock);
            Assert.False(string.IsNullOrWhiteSpace(variant.VariantKey));
        }

        [Fact]
        public void ParseVariantOptionsWithoutDiscount_ShouldCopyFinalPrice()
        {
            var path = FindFixturePath("iphone 16");
            var html = LoadHtml(path);
            var provider = new GooshiOnlineProvider();

            var products = provider.ParseHtmlToProducts("https://gooshi.online/product/iphone-16", html);

            var product = products.Single(p => p.PriceWithDiscount == 130_993_300);
            Assert.Equal(130_993_300, product.Price);
            Assert.True(product.IsInBox);
        }

        [Fact]
        public void ParseVariantsWithMostlyZeroPrices_ShouldReturnOnlyPricedVariant()
        {
            var path = FindFixturePath("xiaomi-14t-5g-512gb");
            var html = LoadHtml(path);
            var provider = new GooshiOnlineProvider();

            var result = provider.ParseHtml("https://gooshi.online/product/xiaomi-14t", html);

            var variant = Assert.Single(result.Variants);
            Assert.Equal(59_393_300, variant.Price);
            Assert.True(variant.InStock);
        }

        [Fact]
        public void ParseOutOfStockVariants_ShouldReturnNoPricedVariants()
        {
            var path = FindFixturePath("Galaxy S21 Ultra 5G");
            var html = LoadHtml(path);
            var provider = new GooshiOnlineProvider();

            var result = provider.ParseHtml("https://gooshi.online/product/galaxy-s21-ultra", html);

            Assert.Empty(result.Variants);
            Assert.Equal(GooshiOnlinePriceSource.None, result.PriceSource);
            Assert.Contains("No data-price", result.RejectionReasons);
        }

        [Fact]
        public void ParseVariantLabels_ShouldCaptureWarrantyAndPartNumber()
        {
            // File: خرید ساعت هوشمند اپل SE 2024 - قیمت و ویژگی_ها _ گوشی آنلاین - In Stock apple smartwatch product page.html
            var path = FindFixturePath("اپل SE 2024");
            var html = LoadHtml(path);
            var provider = new GooshiOnlineProvider();

            var result = provider.ParseHtml("https://gooshi.online/product/apple-se-2024", html);

            var variant = result.Variants.First(v => v.PartNumber == "wse2024-40");
            Assert.Contains("18", variant.Warranty);
            Assert.False(string.IsNullOrWhiteSpace(variant.VariantKey));
        }

        [Fact]
        public void ParseNegativeStockVariants_ShouldReturnOutOfStock()
        {
            // File: out of stock mobile product page - urgent to fix.html
            // This product has variants with data-stock="-3" (negative) and valid prices
            var path = FindFixturePath("urgent to fix");
            var html = LoadHtml(path);
            var provider = new GooshiOnlineProvider();

            var result = provider.ParseHtml("https://gooshi.online/samsung-galaxy-a73-5g-256gb-8gb-ram-dual-sim-mobile-phone", html);

            // Should have priced variants (those with data-price > 0)
            Assert.NotEmpty(result.Variants);
            Assert.Equal(GooshiOnlinePriceSource.VariantOptions, result.PriceSource);

            // All variants should be out of stock (data-stock="-3")
            Assert.All(result.Variants, v => Assert.False(v.InStock));

            // Verify at least one variant has correct price
            var pricedVariant = result.Variants.First(v => v.Price == 300_000);
            Assert.False(pricedVariant.InStock);
        }

        [Fact]
        public void ParseJsonLdFallback_ShouldNormalizeScaleMismatch()
        {
            var html = @"
<!DOCTYPE html>
<html>
  <head>
    <script type=""application/ld+json"">
    {
      ""@context"": ""https://schema.org"",
      ""@type"": ""Product"",
      ""name"": ""Sample"",
      ""offers"": {
        ""@type"": ""Offer"",
        ""price"": ""1000000"",
        ""availability"": ""https://schema.org/InStock""
      }
    }
    </script>
  </head>
  <body>
    <h1>Sample</h1>
    <span class=""product-price"">100000</span>
  </body>
</html>";

            var provider = new GooshiOnlineProvider();
            var result = provider.ParseHtml("https://gooshi.online/product/sample", html);

            Assert.Equal(GooshiOnlinePriceSource.JsonLd, result.PriceSource);
            var variant = Assert.Single(result.Variants);
            Assert.Equal(100_000, variant.Price);
            Assert.Contains("Scale mismatch", result.RejectionReasons);
        }

        private static string LoadHtml(string path)
        {
            return File.ReadAllText(path);
        }

        private static string FindFixturePath(string contains)
        {
            var root = GetFixtureRoot();
            var matches = Directory.EnumerateFiles(root, "*", SearchOption.AllDirectories)
                .Where(path => Path.GetFileName(path).Contains(contains, StringComparison.OrdinalIgnoreCase))
                .ToList();

            if (matches.Count == 0)
            {
                throw new FileNotFoundException($"Fixture matching '{contains}' not found under {root}.");
            }

            return matches[0];
        }

        private static string GetFixtureRoot()
        {
            var directory = new DirectoryInfo(AppContext.BaseDirectory);
            while (directory != null && !File.Exists(Path.Combine(directory.FullName, "Viravin.sln")))
            {
                directory = directory.Parent;
            }

            if (directory == null)
            {
                throw new DirectoryNotFoundException("Unable to locate repo root containing Viravin.sln.");
            }

            return Path.Combine(directory.FullName, "Test", "VWare.Crawler.Lab", "Fixtures", "Gooshi-Online");
        }
    }
}
