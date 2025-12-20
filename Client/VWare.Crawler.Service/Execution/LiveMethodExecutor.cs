using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Crawler.Core;
using Domains.Enums;
using Domains.ViewModels;
using Microsoft.Extensions.Logging;
using VWare.Crawler.Service.Diagnostics;
using VWare.Crawler.Service.Domain;
using VWare.Crawler.Service.Interfaces;

namespace VWare.Crawler.Service.Execution
{
    public sealed class LiveMethodExecutor : IMethodExecutor
    {
        private readonly ILogger<LiveMethodExecutor> _logger;

        public LiveMethodExecutor(ILogger<LiveMethodExecutor> logger)
        {
            _logger = logger;
        }

        public CrawlSource Source => CrawlSource.Live;

        public async Task<CrawlParseResult> ExecuteAsync(CrawlExecutionContext context, CancellationToken cancellationToken)
        {
            var attempt = context.Attempt;
            var creator = attempt.ShopProfile.Creator;
            var link = attempt.Target.Url;

            if (context.Timeout <= TimeSpan.Zero)
            {
                return await CrawlLinkAsync(attempt, creator, context.RetryPolicy, cancellationToken);
            }

            using var timeoutCts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            timeoutCts.CancelAfter(context.Timeout);

            var crawlTask = CrawlLinkAsync(attempt, creator, context.RetryPolicy, timeoutCts.Token);
            var delayTask = Task.Delay(context.Timeout, cancellationToken);

            var completed = await Task.WhenAny(crawlTask, delayTask);
            if (completed == crawlTask)
            {
                return await crawlTask;
            }

            ObserveLateFaults(crawlTask, attempt.Target.Shop, link);

            if (cancellationToken.IsCancellationRequested)
            {
                throw new OperationCanceledException(cancellationToken);
            }

            return BuildTimeoutParseResult(attempt.Target.Shop, link, $"timeout-after-{(int)context.Timeout.TotalSeconds}s");
        }

        private async Task<CrawlParseResult> CrawlLinkAsync(
            CrawlAttempt attempt,
            ShopCreator creator,
            CrawlRetryPolicy retryPolicy,
            CancellationToken cancellationToken)
        {
            var target = attempt.Target;
            try
            {
                var products = await retryPolicy.ExecuteAsync(
                    _ => creator.GetDataAsync(target.Url, cancellationToken),
                    cancellationToken);

                var fetchResult = new CrawlFetchResult
                {
                    Target = target,
                    CapturedAtUtc = DateTime.UtcNow,
                    ParsedProducts = products
                };

                var warnings = products.Count == 0 ? new List<string> { "no-products" } : new List<string>();
                return new CrawlParseResult
                {
                    FetchResult = fetchResult,
                    Products = products,
                    Warnings = warnings,
                    IsSuccess = products.Count > 0
                };
            }
            catch (OperationCanceledException ex)
            {
                return BuildTimeoutParseResult(target.Shop, target.Url, ex.Message);
            }
            catch (Exception ex)
            {
                var fetchResult = new CrawlFetchResult
                {
                    Target = target,
                    CapturedAtUtc = DateTime.UtcNow,
                    ErrorType = CrawlErrorClassifier.Classify(ex),
                    ErrorMessage = ex.Message
                };

                return new CrawlParseResult
                {
                    FetchResult = fetchResult,
                    Products = Array.Empty<ProductShopViewModel>(),
                    Warnings = new List<string> { "fetch-failed" },
                    IsSuccess = false
                };
            }
        }

        private void ObserveLateFaults(Task<CrawlParseResult> crawlTask, Shop shop, string link)
        {
            _ = crawlTask.ContinueWith(
                task => _logger.LogWarning(
                    task.Exception,
                    "Crawl task faulted after timeout. Shop={Shop} Url={Url}",
                    shop,
                    link),
                TaskContinuationOptions.OnlyOnFaulted);
        }

        private static CrawlParseResult BuildTimeoutParseResult(Shop shop, string link, string? message)
        {
            return BuildErrorParseResult(shop, link, CrawlErrorType.Timeout, message);
        }

        private static CrawlParseResult BuildErrorParseResult(Shop shop, string link, CrawlErrorType errorType, string? message)
        {
            var target = new CrawlTarget
            {
                Shop = shop,
                Url = link,
                UrlKind = CrawlUrlKind.Product
            };

            var fetchResult = new CrawlFetchResult
            {
                Target = target,
                CapturedAtUtc = DateTime.UtcNow,
                ErrorType = errorType,
                ErrorMessage = message
            };

            return new CrawlParseResult
            {
                FetchResult = fetchResult,
                Products = Array.Empty<ProductShopViewModel>(),
                Warnings = new List<string> { "fetch-failed" },
                IsSuccess = false
            };
        }
    }
}
