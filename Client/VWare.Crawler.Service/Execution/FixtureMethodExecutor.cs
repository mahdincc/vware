using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using VWare.Crawler.Service.Domain;
using VWare.Crawler.Service.Interfaces;
using VWare.Crawler.Service.Shops;

namespace VWare.Crawler.Service.Execution
{
    public sealed class FixtureMethodExecutor : IMethodExecutor
    {
        private readonly FixtureCrawlProvider _fixtureProvider;
        private readonly ShopParserRegistry _parserRegistry;

        public FixtureMethodExecutor(FixtureCrawlProvider fixtureProvider, ShopParserRegistry parserRegistry)
        {
            _fixtureProvider = fixtureProvider;
            _parserRegistry = parserRegistry;
        }

        public CrawlSource Source => CrawlSource.Fixtures;

        public async Task<CrawlParseResult> ExecuteAsync(CrawlExecutionContext context, CancellationToken cancellationToken)
        {
            var fetchResult = await _fixtureProvider.FetchAsync(context.Attempt.Target, cancellationToken);
            if (fetchResult.ParsedProducts != null)
            {
                return new CrawlParseResult
                {
                    FetchResult = fetchResult,
                    Products = fetchResult.ParsedProducts,
                    Warnings = new List<string>(),
                    IsSuccess = fetchResult.ParsedProducts.Count > 0
                };
            }

            var parser = _parserRegistry.Resolve(fetchResult.Target.Shop);
            if (parser == null)
            {
                return new CrawlParseResult
                {
                    FetchResult = fetchResult,
                    Products = new List<Domains.ViewModels.ProductShopViewModel>(),
                    Warnings = new List<string> { "parser-missing" },
                    IsSuccess = false
                };
            }

            return await parser.ParseAsync(fetchResult, cancellationToken);
        }
    }
}
