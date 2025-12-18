using System;
using System.Collections.Generic;
using Domains.ViewModels;
using VWare.Crawler.Service.Domain;
using VWare.Crawler.Service.Interfaces;

namespace VWare.Crawler.Service.Normalization
{
    public sealed class DefaultNormalizer : INormalizer
    {
        public NormalizedOffer Normalize(CrawlParseResult parseResult, ProductShopViewModel product)
        {
            var target = parseResult.FetchResult.Target;
            var sourceUrl = !string.IsNullOrWhiteSpace(product.Link) ? product.Link : target.Url;
            var externalId = NormalizeToken(product.PartNumber);
            var title = NormalizeText(!string.IsNullOrWhiteSpace(product.Name) ? product.Name : product.EnName);
            var brand = NormalizeText(product.Brand);
            var seller = NormalizeText(product.Seller);
            var color = NormalizeText(product.Color);
            var warranty = NormalizeText(string.IsNullOrWhiteSpace(product.Warranty) ? product.Guarantee : product.Warranty);
            var status = NormalizeText(product.Status);

            var attributes = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            if (!string.IsNullOrWhiteSpace(color))
            {
                attributes["color"] = color;
            }
            if (!string.IsNullOrWhiteSpace(warranty))
            {
                attributes["warranty"] = warranty;
            }
            if (!string.IsNullOrWhiteSpace(externalId))
            {
                attributes["partNumber"] = externalId;
            }
            if (!string.IsNullOrWhiteSpace(seller))
            {
                attributes["seller"] = seller;
            }

            var variantKey = BuildVariantKey(externalId, color, warranty, seller);

            var price = product.Price > 0 ? (decimal?)product.Price : null;
            var priceWithDiscount = product.PriceWithDiscount > 0 ? (decimal?)product.PriceWithDiscount : null;
            var stockStatus = !string.IsNullOrWhiteSpace(status)
                ? status
                : price.HasValue
                    ? "in-stock"
                    : "unknown";

            var currency = !string.IsNullOrWhiteSpace(product.PriceUnit)
                ? product.PriceUnit
                : price.HasValue ? "IRT" : null;

            var offer = new NormalizedOffer
            {
                SourceShop = target.Shop,
                SourceUrl = sourceUrl,
                ExternalId = externalId,
                Title = title,
                Brand = brand,
                Seller = seller,
                VariantKey = variantKey,
                VariantAttributes = attributes,
                Price = price,
                PriceWithDiscount = priceWithDiscount,
                StockStatus = stockStatus,
                Currency = currency,
                CapturedAtUtc = parseResult.FetchResult.CapturedAtUtc,
                RawHash = parseResult.FetchResult.RawHash,
                ParseWarnings = parseResult.Warnings
            };

            offer.NormalizedHash = NormalizationHasher.ComputeHash(offer);
            return offer;
        }

        private static string BuildVariantKey(string? externalId, string? color, string? warranty, string? seller)
        {
            if (!string.IsNullOrWhiteSpace(externalId))
            {
                return externalId;
            }

            var parts = new List<string>();
            if (!string.IsNullOrWhiteSpace(color))
            {
                parts.Add(color);
            }
            if (!string.IsNullOrWhiteSpace(warranty))
            {
                parts.Add(warranty);
            }
            if (!string.IsNullOrWhiteSpace(seller))
            {
                parts.Add(seller);
            }

            return parts.Count == 0 ? "default" : string.Join('|', parts);
        }

        private static string? NormalizeText(string? value)
        {
            return string.IsNullOrWhiteSpace(value) ? null : value.Trim();
        }

        private static string? NormalizeToken(string? value)
        {
            return string.IsNullOrWhiteSpace(value) ? null : value.Trim();
        }
    }
}
