using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Crawler.Base;
using Crawler.Clients;
using Crawler.Interfaces;
using Crawler.Models.Domains;
using Crawler.Providers.Lipak;
using Domains.Enums;
using Domains.Models.Crawler;
using Domains.ViewModels;
using GiliX.Common;
using Serilog;

namespace Crawler.Providers
{
    public class LipakProvider : BaseProvider, IShopFactory, ICancellableShopFactory
    {
        #region Fields and Variables
        public string Name => "Lipak";

        public ConsoleColor Color => ConsoleColor.DarkYellow;

        public string BaseUrl => "https://lipak.com/";

        public bool IsActive { get; set; }

        public CrawlerOptions? Options { get; set; }

        public string? Username => null;

        public string? Password => null;
        #endregion

        #region Main Methods
        public Task<List<ProductShopViewModel>> GetDataAsync(string url)
        {
            return GetDataAsync(url, CancellationToken.None);
        }

        public async Task<List<ProductShopViewModel>> GetDataAsync(string url, CancellationToken cancellationToken)
        {
            var options = Options ?? new CrawlerOptions();
            if (options.Method == CrawlerMethod.Selenium)
            {
                Log.Warning("Lipak: Selenium method requested; using HTTP parser instead.");
            }

            return await GetDataHttpAsync(url, options, cancellationToken);
        }
        #endregion

        #region Methods
        private async Task<List<ProductShopViewModel>> GetDataHttpAsync(string url, CrawlerOptions options, CancellationToken cancellationToken)
        {
            url = NormalizeUrl(url);

            var client = new LipakHttpClient(options: BuildClientOptions(options));
            var html = await client.GetHtmlAsync(url, cancellationToken);
            if (string.IsNullOrWhiteSpace(html))
            {
                Log.Warning("Lipak: Empty response. Url={Url}", url);
                return new List<ProductShopViewModel>();
            }

            var parser = new LipakProductParser();
            var parseResult = parser.Parse(url, html, new LipakProductParserOptions
            {
                EnableDebugLogging = options.ShowChrome,
                EnablePayloadDump = options.ShowChrome
            });

            if (parseResult.Product == null)
            {
                Log.Warning("Lipak: Parse failed. Url={Url} Warnings={Warnings}", url, parseResult.Warnings);
                return new List<ProductShopViewModel>();
            }

            var product = parseResult.Product;
            var output = new List<ProductShopViewModel>(product.Variants.Count);
            foreach (var variant in product.Variants)
            {
                var status = variant.InStock ? "in-stock" : "out-of-stock";
                if (variant.InStock && variant.FinalPrice == null)
                {
                    status = "unknown";
                }

                output.Add(new ProductShopViewModel
                {
                    Link = product.ProductUrl,
                    Name = product.Title ?? product.EnglishTitle ?? string.Empty,
                    EnName = product.EnglishTitle,
                    Category = product.Category ?? string.Empty,
                    Brand = product.Brand ?? string.Empty,
                    Warranty = variant.WarrantyName,
                    Guarantee = variant.WarrantyId,
                    PartNumber = variant.VariantKey,
                    Status = status,
                    Seller = Name,
                    SellerLink = BaseUrl,
                    DeliveryType = "Online",
                    Color = variant.ColorName ?? string.Empty,
                    Price = variant.FinalPrice ?? 0,
                    PriceWithDiscount = 0,
                    PriceDiscountPercent = 0,
                    PriceUnit = variant.Currency,
                    IsInBox = variant.InStock
                });
            }

            return output;
        }

        private string NormalizeUrl(string url)
        {
            url = url.UrlCorrection();
            if (!url.StartsWith(BaseUrl, StringComparison.OrdinalIgnoreCase))
            {
                url = BaseUrl + url.TrimStart('/');
            }
            return url;
        }

        private static LipakHttpClientOptions BuildClientOptions(CrawlerOptions options)
        {
            var delayMs = (int)(Math.Max(0.1m, options.Delay) * 1000);
            return new LipakHttpClientOptions
            {
                MaxAttempts = Math.Max(1, options.RepeatCount),
                BaseDelay = TimeSpan.FromMilliseconds(delayMs),
                MaxDelay = TimeSpan.FromMilliseconds(Math.Max(500, delayMs * 8))
            };
        }
        #endregion
    }
}
