using System.Collections.Generic;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using Domains.Enums;
using Domains.ViewModels;
using HtmlAgilityPack;
using VWare.Crawler.Service.Domain;
using VWare.Crawler.Service.Interfaces;

namespace VWare.Crawler.Service.Parsers
{
    public sealed class GooshiOnlineFixtureParser : IShopPageParser
    {
        private static readonly Regex SkuRegex = new(@"sku:\s*'(?<sku>[^']+)'", RegexOptions.IgnoreCase | RegexOptions.Compiled);
        private static readonly Regex PriceRegex = new(@"price:\s*(?<price>\d+)", RegexOptions.IgnoreCase | RegexOptions.Compiled);
        private static readonly Regex AvailabilityRegex = new(@"isAvailable:\s*(?<value>true|false)", RegexOptions.IgnoreCase | RegexOptions.Compiled);

        public Shop Shop => Shop.GooshiOnline;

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

            var ogTitle = document.DocumentNode.SelectSingleNode("//meta[@property='og:title']")?.GetAttributeValue("content", null);
            var title = ogTitle ?? document.DocumentNode.SelectSingleNode("//title")?.InnerText?.Trim();

            var sku = SkuRegex.Match(fetchResult.RawContent).Groups["sku"].Value;
            var priceMatch = PriceRegex.Match(fetchResult.RawContent);
            var price = priceMatch.Success && long.TryParse(priceMatch.Groups["price"].Value, out var parsedPrice) ? parsedPrice : 0;

            var availabilityMatch = AvailabilityRegex.Match(fetchResult.RawContent);
            var available = availabilityMatch.Success && bool.TryParse(availabilityMatch.Groups["value"].Value, out var parsedAvailable)
                ? parsedAvailable
                : (bool?)null;

            if (price == 0)
            {
                warnings.Add("price-missing");
            }

            var product = new ProductShopViewModel
            {
                Link = fetchResult.Target.Url,
                Name = title ?? fetchResult.Target.Url,
                EnName = null,
                Category = string.Empty,
                Brand = string.Empty,
                Warranty = null,
                Guarantee = null,
                PartNumber = string.IsNullOrWhiteSpace(sku) ? null : sku,
                Status = available.HasValue ? (available.Value ? "in-stock" : "out-of-stock") : null,
                Seller = "GooshiOnline",
                SellerLink = "https://gooshi.online",
                DeliveryType = string.Empty,
                Color = string.Empty,
                Price = price,
                PriceWithDiscount = 0,
                PriceDiscountPercent = 0,
                PriceUnit = price > 0 ? "IRT" : null,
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
    }
}
