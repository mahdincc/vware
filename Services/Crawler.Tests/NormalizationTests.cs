using System;
using System.Collections.Generic;
using Domains.Enums;
using Domains.ViewModels;
using VWare.Crawler.Service.Domain;
using VWare.Crawler.Service.Normalization;
using Xunit;

namespace Crawler.Tests
{
    public class NormalizationTests
    {
        [Fact]
        public void Normalizer_UsesPartNumber_AsVariantKey()
        {
            var normalizer = new DefaultNormalizer();
            var parseResult = BuildParseResult();
            var product = BuildProduct();
            product.PartNumber = "sku-123";

            var offer = normalizer.Normalize(parseResult, product);

            Assert.Equal("sku-123", offer.VariantKey);
        }

        [Fact]
        public void NormalizedHash_Changes_WhenPriceChanges()
        {
            var normalizer = new DefaultNormalizer();
            var parseResult = BuildParseResult();
            var product = BuildProduct();
            product.Price = 1000;

            var offerA = normalizer.Normalize(parseResult, product);

            product.Price = 2000;
            var offerB = normalizer.Normalize(parseResult, product);

            Assert.NotEqual(offerA.NormalizedHash, offerB.NormalizedHash);
        }

        [Fact]
        public void Normalizer_DefaultsCurrency_WhenPriceUnitMissing()
        {
            var normalizer = new DefaultNormalizer();
            var parseResult = BuildParseResult();
            var product = BuildProduct();
            product.PriceUnit = null;
            product.Price = 1500;

            var offer = normalizer.Normalize(parseResult, product);

            Assert.Equal("IRT", offer.Currency);
        }

        private static CrawlParseResult BuildParseResult()
        {
            var target = new CrawlTarget
            {
                Shop = Shop.Kalamik,
                Url = "https://example.com/product"
            };

            var fetch = new CrawlFetchResult
            {
                Target = target,
                CapturedAtUtc = DateTime.UtcNow,
                RawHash = "raw-hash"
            };

            return new CrawlParseResult
            {
                FetchResult = fetch,
                Products = new List<ProductShopViewModel>(),
                Warnings = new List<string>(),
                IsSuccess = true
            };
        }

        private static ProductShopViewModel BuildProduct()
        {
            return new ProductShopViewModel
            {
                Link = "https://example.com/product",
                Name = "Example",
                Category = "Phones",
                Brand = "Brand",
                Seller = "Seller",
                SellerLink = "https://example.com",
                DeliveryType = "",
                Color = "Black",
                Price = 1000,
                PriceWithDiscount = 0,
                PriceDiscountPercent = 0,
                IsInBox = false
            };
        }
    }
}
