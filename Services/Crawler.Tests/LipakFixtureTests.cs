using System;
using System.IO;
using System.Linq;
using Crawler.Providers.Lipak;
using Domains.Enums;
using Domains.ViewModels;
using VWare.Crawler.Service.Execution;
using Xunit;

namespace Crawler.Tests
{
    public class LipakFixtureTests
    {
        [Fact]
        public void ParseInStockProduct_ShouldSelectSalePrice()
        {
            var path = FindFixturePath("m88-retro-game-console-game");
            var html = LoadHtml(path);
            var parser = new LipakProductParser();

            var result = parser.Parse("https://lipak.com/categories/console/lp-m88-retro-game-console-game/", html);

            Assert.NotNull(result.Product);
            var product = result.Product!;
            var variant = Assert.Single(product.Variants);
            Assert.True(variant.InStock);
            Assert.Equal("a3000231-4abd-472d-9bca-ec2ff13e26e8", variant.VariantKey);
            Assert.Equal(7_999_000L, variant.FinalPrice);
        }

        [Fact]
        public void ParseInStockVariants_ShouldKeepStableKeys()
        {
            var path = FindFixturePath("airpods-pro-2-type-c-2023");
            var html = LoadHtml(path);
            var parser = new LipakProductParser();

            var result = parser.Parse("https://lipak.com/categories/hands-free/lp-apple-airpods-pro-2-type-c-2023/", html);

            Assert.NotNull(result.Product);
            var product = result.Product!;
            Assert.Equal(4, product.Variants.Count);
            Assert.All(product.Variants, variant => Assert.Equal(variant.VariantId, variant.VariantKey));
        }

        [Fact]
        public void ParseOutOfStockProduct_ShouldReturnOutOfStockVariants()
        {
            var path = FindFixturePath("ps5-lp-sony-game-console-playstation-5-slim-digital-2015");
            var html = LoadHtml(path);
            var parser = new LipakProductParser();

            var result = parser.Parse("https://lipak.com/categories/ps5/lp-sony-game-console-playstation-5-slim-digital-2015-1tb-america-cfi-2015/", html);

            Assert.NotNull(result.Product);
            var product = result.Product!;
            Assert.Equal(2, product.Variants.Count);
            Assert.All(product.Variants, variant => Assert.False(variant.InStock));
            Assert.All(product.Variants, variant => Assert.Null(variant.FinalPrice));
        }

        [Fact]
        public void ParseCategoryPage_ShouldReturnSeedUrls()
        {
            var path = FindFixturePath("lipak-com-categories-mobile.txt");
            var html = LoadHtml(path);
            var parser = new LipakCategoryParser();

            var result = parser.Parse("https://lipak.com/categories/mobile/", html);

            Assert.True(result.IsSuccess);
            Assert.Equal(12, result.Seeds.Count);
            Assert.Contains(result.Seeds, seed => seed.Url == "https://lipak.com/categories/mobile/lp-iphone-17-pro-max-512gb-12gb-ram/");
        }

        [Fact]
        public void ParsePartiallyInStockProduct_ShouldMarkOnlyLimeGreenAsInStock()
        {
            var path = FindFixturePath("categories-mobile-lp-samsung-galaxy-a36");
            var html = LoadHtml(path);
            var parser = new LipakProductParser();

            var result = parser.Parse("https://lipak.com/categories/mobile/lp-samsung-galaxy-a36-5g-8-256gb/", html);

            Assert.NotNull(result.Product);
            var product = result.Product!;
            Assert.Equal(15, product.Variants.Count);

            var inStock = product.Variants.Where(v => v.InStock).ToList();
            Assert.Single(inStock);
            Assert.Equal("سبز لیمویی", inStock[0].ColorName);
            Assert.Equal(42_699_000L, inStock[0].FinalPrice);

            var blacks = product.Variants.Where(v => v.ColorName == "مشکی").ToList();
            Assert.NotEmpty(blacks);
            Assert.All(blacks, v => Assert.False(v.InStock));
            Assert.All(blacks, v => Assert.Null(v.FinalPrice));
        }

        [Fact]
        public void SelectVariant_RequestedBlack_OnlyLimeGreenInStock_ShouldNotReturnBlackPrice()
        {
            var path = FindFixturePath("categories-mobile-lp-samsung-galaxy-a36");
            var html = LoadHtml(path);
            var parser = new LipakProductParser();
            var parseResult = parser.Parse("https://lipak.com/categories/mobile/lp-samsung-galaxy-a36-5g-8-256gb/", html);

            Assert.NotNull(parseResult.Product);
            var products = parseResult.Product!.Variants.Select(v =>
            {
                var status = v.InStock ? "in-stock" : "out-of-stock";
                if (v.InStock && v.FinalPrice == null) status = "unknown";
                return new ProductShopViewModel
                {
                    Link = "https://lipak.com/categories/mobile/lp-samsung-galaxy-a36-5g-8-256gb/",
                    Name = "Samsung Galaxy A36 5G",
                    Category = "mobile",
                    Brand = "Samsung",
                    Color = v.ColorName ?? string.Empty,
                    Price = v.FinalPrice ?? 0,
                    PriceWithDiscount = 0,
                    Status = status,
                    IsInBox = v.InStock,
                    PartNumber = v.VariantKey,
                    Warranty = v.WarrantyName,
                    Guarantee = v.WarrantyId,
                    Seller = "Lipak",
                    SellerLink = "https://lipak.com/",
                    DeliveryType = "Online",
                    PriceUnit = v.Currency,
                };
            }).ToList();

            // Verify no Black variant is both in-stock and priced
            var blackProducts = products.Where(p => p.Color == "مشکی").ToList();
            Assert.NotEmpty(blackProducts);
            Assert.All(blackProducts, p =>
            {
                Assert.Equal("out-of-stock", p.Status);
                Assert.False(p.IsInBox);
                Assert.Equal(0, p.Price);
            });

            // Relaxed color matching should still reject Black vs Lime Green
            var selector = new SupplierPriceSelector();
            var result = selector.Select(
                Shop.Lipak,
                "مشکی",
                "مشکی",
                false,
                null,
                null,
                null,
                products);

            Assert.Null(result.Price);
            Assert.Equal("NOT_FOUND", result.StatusCode);
            Assert.Equal("NoColorMatch", result.VariantMatchStatus);
        }

        [Theory]
        [InlineData("samsung-galaxy-a55-5g-8-256-vietnam - empty responses")]
        [InlineData("samsung-a05s-sm-a057f-ds-6-128 - empty responses")]
        public void ParseEmptyResponseFixture_ShouldExtractVariants(string fixtureKey)
        {
            var path = FindFixturePath(fixtureKey);
            var html = LoadHtml(path);
            var parser = new LipakProductParser();

            var result = parser.Parse($"https://lipak.com/categories/mobile/lp-fixture-test/", html);

            Assert.True(result.IsSuccess, $"Parse failed with warnings: {string.Join("; ", result.Warnings)}");
            Assert.NotNull(result.Product);
            Assert.NotEmpty(result.Product!.Variants);
        }

        private static string LoadHtml(string path)
        {
            var raw = File.ReadAllText(path);
            return LipakNuxtPayloadExtractor.NormalizeHtml(raw);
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

            return Path.Combine(directory.FullName, "Test", "VWare.Crawler.Lab", "Fixtures", "Lipak");
        }
    }
}
