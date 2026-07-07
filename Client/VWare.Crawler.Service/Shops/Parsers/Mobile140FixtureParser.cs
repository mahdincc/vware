using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Crawler.Clients;
using Crawler.Providers;
using Domains.Enums;
using Domains.ViewModels;
using VWare.Crawler.Service.Domain;
using VWare.Crawler.Service.Interfaces;

namespace VWare.Crawler.Service.Shops
{
    public sealed class Mobile140FixtureParser : IShopPageParser
    {
        private readonly Mobile140ProductMapper _mapper;

        public Mobile140FixtureParser()
            : this(new Mobile140ProductMapper())
        {
        }

        public Mobile140FixtureParser(Mobile140ProductMapper mapper)
        {
            _mapper = mapper;
        }

        public Shop Shop => Shop.Mobile140;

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

            var raw = fetchResult.RawContent;
            Mobile140Product? product = null;

            if (raw.Contains("__NEXT_DATA__", StringComparison.OrdinalIgnoreCase) ||
                raw.Contains("<html", StringComparison.OrdinalIgnoreCase))
            {
                if (!_mapper.TryParseProductFromNextData(raw, out product))
                {
                    warnings.Add("next-data-missing");
                }
            }
            else if (TryExtractResponseJson(raw, out var json) && _mapper.TryParseProductPreviewJson(json, out var preview))
            {
                product = preview?.Data;
            }
            else
            {
                warnings.Add("preview-json-missing");
            }

            if (product == null)
            {
                return Task.FromResult(new CrawlParseResult
                {
                    FetchResult = fetchResult,
                    Products = new List<ProductShopViewModel>(),
                    Warnings = warnings,
                    IsSuccess = false
                });
            }

            var slug = product.Slug;
            if (string.IsNullOrWhiteSpace(slug) && !Mobile140ProductMapper.TryExtractSlug(fetchResult.Target.Url, out slug))
            {
                slug = fetchResult.Target.Url;
            }

            var resolvedUrl = Mobile140ProductMapper.ResolveProductUrl(fetchResult.Target.Url, slug);
            var products = _mapper.MapToProducts(product, resolvedUrl, slug ?? string.Empty);
            if (products.Count == 0)
            {
                warnings.Add("variants-missing");
            }

            return Task.FromResult(new CrawlParseResult
            {
                FetchResult = fetchResult,
                Products = products,
                Warnings = warnings,
                IsSuccess = products.Count > 0
            });
        }

        private static bool TryExtractResponseJson(string raw, out string json)
        {
            json = string.Empty;
            if (string.IsNullOrWhiteSpace(raw))
            {
                return false;
            }

            var markerIndex = raw.IndexOf("response body", StringComparison.OrdinalIgnoreCase);
            var start = markerIndex >= 0 ? raw.IndexOf('{', markerIndex) : raw.IndexOf('{');
            if (start < 0)
            {
                var trimmed = raw.Trim();
                if (trimmed.StartsWith("{", StringComparison.Ordinal))
                {
                    json = trimmed;
                    return true;
                }

                return false;
            }

            var end = raw.LastIndexOf('}');
            if (end <= start)
            {
                return false;
            }

            json = raw.Substring(start, end - start + 1).Trim();
            return !string.IsNullOrWhiteSpace(json);
        }
    }
}
