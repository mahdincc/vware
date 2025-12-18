using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Crawler.Providers;
using Domains.ViewModels;
using VWare.Crawler.Service.Domain;
using Domains.Enums;
using VWare.Crawler.Service.Interfaces;

namespace VWare.Crawler.Service.Parsers
{
    public sealed class KalamikFixtureParser : IShopPageParser
    {
        private readonly KalamikProvider _provider;

        public KalamikFixtureParser(KalamikProvider provider)
        {
            _provider = provider;
        }

        public Shop Shop => Shop.Kalamik;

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

            var products = _provider.ParseHtmlSnapshot(fetchResult.Target.Url, fetchResult.RawContent);
            var success = products.Count > 0;

            return Task.FromResult(new CrawlParseResult
            {
                FetchResult = fetchResult,
                Products = products,
                Warnings = warnings,
                IsSuccess = success
            });
        }
    }
}
