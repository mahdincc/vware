using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Crawler.Base;
using Crawler.Clients;
using Crawler.Interfaces;
using Domains.Enums;
using Domains.Models.Crawler;
using Domains.ViewModels;
using GiliX.Common;
using Serilog;

namespace Crawler.Providers
{
    public class Mobile140Provider : BaseProvider, IShopFactory, ICancellableShopFactory
    {
        public string Name => Mobile140ProductMapper.SellerName;

        public ConsoleColor Color => ConsoleColor.Blue;

        public string BaseUrl => $"{Mobile140ProductMapper.BaseStoreUrl}/";

        public bool IsActive { get; set; }

        public CrawlerOptions? Options { get; set; }

        public string? Username => null;

        public string? Password => null;

        private readonly Mobile140ApiClient _apiClient;
        private readonly Mobile140ProductMapper _mapper;

        public Mobile140Provider() : this(null, null) { }

        public Mobile140Provider(Mobile140ApiClient? apiClient, Mobile140ProductMapper? mapper)
        {
            _apiClient = apiClient ?? new Mobile140ApiClient();
            _mapper = mapper ?? new Mobile140ProductMapper();
        }

        public Task<List<ProductShopViewModel>> GetDataAsync(string url)
        {
            return GetDataAsync(url, CancellationToken.None);
        }

        public async Task<List<ProductShopViewModel>> GetDataAsync(string url, CancellationToken cancellationToken)
        {
            var options = Options ?? new CrawlerOptions();
            if (options.Method == CrawlerMethod.Selenium)
            {
                Log.Warning("{Name}: Selenium configured for Mobile140; using API instead.", GetThis());
            }

            return await GetDataApiAsync(url, options, cancellationToken);
        }

        public List<ProductShopViewModel> ParseHtmlSnapshot(string url, string html)
        {
            if (!_mapper.TryParseProductFromNextData(html, out var product) || product == null)
            {
                return new List<ProductShopViewModel>();
            }

            var slug = product.Slug;
            if (string.IsNullOrWhiteSpace(slug) && !Mobile140ProductMapper.TryExtractSlug(url, out slug))
            {
                slug = url;
            }

            var resolvedUrl = Mobile140ProductMapper.ResolveProductUrl(url, product.Slug ?? slug);
            return _mapper.MapToProducts(product, resolvedUrl, product.Slug ?? slug ?? string.Empty);
        }

        private async Task<List<ProductShopViewModel>> GetDataApiAsync(
            string url,
            CrawlerOptions options,
            CancellationToken cancellationToken)
        {
            var products = new List<ProductShopViewModel>();
            var normalizedUrl = url.UrlCorrection();

            if (!Mobile140ProductMapper.TryExtractSlug(normalizedUrl, out var slug) || string.IsNullOrWhiteSpace(slug))
            {
                Log.Warning("{Name}: Unable to extract slug from {Url}.", GetThis(), normalizedUrl);
                return products;
            }

            var attemptLimit = Math.Max(1, options.RepeatCount);
            for (var attempt = 1; attempt <= attemptLimit; attempt++)
            {
                var response = await _apiClient.GetProductPreviewAsync(slug, cancellationToken);
                var product = response?.Data;
                if (product == null)
                {
                    if (attempt == attemptLimit)
                    {
                        Log.Warning("{Name}: Mobile140 preview returned no data for {Url} (slug={Slug}).", GetThis(), normalizedUrl, slug);
                    }
                    continue;
                }

                var resolvedUrl = Mobile140ProductMapper.ResolveProductUrl(normalizedUrl, product.Slug ?? slug);
                var mapped = _mapper.MapToProducts(product, resolvedUrl, product.Slug ?? slug);
                if (mapped.Count > 0)
                {
                    return mapped;
                }
            }

            return products;
        }
    }
}
