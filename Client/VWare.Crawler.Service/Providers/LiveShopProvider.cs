using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Crawler.Interfaces;
using Domains.Enums;
using Domains.ViewModels;
using Microsoft.Extensions.Logging;
using VWare.Crawler.Service.Domain;
using VWare.Crawler.Service.Interfaces;
using VWare.Crawler.Service.Orchestration;

namespace VWare.Crawler.Service.Providers
{
    public sealed class LiveShopProvider : ICrawlProvider
    {
        private readonly IShopFactory _shopFactory;
        private readonly CrawlRetryPolicy _retryPolicy;
        private readonly ILogger _logger;

        public LiveShopProvider(IShopFactory shopFactory, CrawlRetryPolicy retryPolicy, ILogger logger)
        {
            _shopFactory = shopFactory;
            _retryPolicy = retryPolicy;
            _logger = logger;
        }

        public async Task<CrawlFetchResult> FetchAsync(CrawlTarget target, CancellationToken cancellationToken)
        {
            try
            {
                var products = await _retryPolicy.ExecuteAsync(
                    attempt => _shopFactory.GetDataAsync(target.Url),
                    cancellationToken);

                return new CrawlFetchResult
                {
                    Target = target,
                    CapturedAtUtc = DateTime.UtcNow,
                    ParsedProducts = products ?? new List<ProductShopViewModel>(),
                    ErrorType = CrawlErrorType.None
                };
            }
            catch (Exception ex)
            {
                var errorType = CrawlErrorClassifier.Classify(ex);
                _logger.LogError(ex, "Live crawl failed for {Shop} {Url}", target.Shop, target.Url);

                return new CrawlFetchResult
                {
                    Target = target,
                    CapturedAtUtc = DateTime.UtcNow,
                    ErrorType = errorType,
                    ErrorMessage = ex.Message
                };
            }
        }
    }
}
