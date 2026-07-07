using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Domains.Enums;
using Domains.Models.Crawler;
using Microsoft.Extensions.Logging;
using VWare.Crawler.Service.Configuration;
using VWare.Crawler.Service.Domain;
using VWare.Crawler.Service.Interfaces;

namespace VWare.Crawler.Service.Execution
{
    public sealed class ShopCrawler : IShopCrawler
    {
        private readonly CrawlerServiceSettings _settings;
        private readonly ShopThrottle _throttle;
        private readonly MethodExecutorResolver _executorResolver;
        private readonly ILogger<ShopCrawler> _logger;

        public ShopCrawler(
            CrawlerServiceSettings settings,
            ShopThrottle throttle,
            MethodExecutorResolver executorResolver,
            ILogger<ShopCrawler> logger)
        {
            _settings = settings;
            _throttle = throttle;
            _executorResolver = executorResolver;
            _logger = logger;
        }

        public async Task<CrawlRunSummary> CrawlAsync(
            Shop shop,
            IReadOnlyList<CrawlAttempt> attempts,
            CrawlPlan plan,
            IDictionary<(Shop Shop, string Link), CrawlParseResult> crawlResults,
            IResultSink resultSink,
            CancellationToken cancellationToken,
            Action? onAttemptCompleted = null)
        {
            var summary = new CrawlRunSummary();
            if (attempts.Count == 0)
            {
                return summary;
            }

            var crawlWatch = Stopwatch.StartNew();
            var method = attempts[0].ShopProfile.Method;
            var executor = _executorResolver.Resolve(plan.Request.Source);
            var options = attempts[0].ShopProfile.Options;
            var retryPolicy = new CrawlRetryPolicy(BuildRetryOptions(options, _settings.RetryPolicy), _logger);
            var timeout = ResolveAttemptTimeout();

            var totalAttempts = attempts.Count;
            var tasks = new List<Task>(attempts.Count);

            _logger.LogInformation(
                "CrawlStart shop={Shop} method={Method} urlHash={UrlHash} attempt={Attempt} durationMs={DurationMs} outcome={Outcome} totalAttempts={TotalAttempts}",
                shop,
                method,
                string.Empty,
                0,
                0,
                "started",
                totalAttempts);

            for (var i = 0; i < attempts.Count; i++)
            {
                var attempt = attempts[i];
                attempt.AttemptIndex = i + 1;

                if (!ShouldCrawl(attempt))
                {
                    continue;
                }

                tasks.Add(Task.Run(async () =>
                {
                    cancellationToken.ThrowIfCancellationRequested();
                    var queuedWatch = Stopwatch.StartNew();
                    using var lease = await _throttle.AcquireAsync(
                        shop,
                        ResolveMinDelayMs(plan.Request.Source, options),
                        ResolveMaxConcurrency(plan.Request.Source, options),
                        cancellationToken);
                    queuedWatch.Stop();
                    attempt.QueuedMs = queuedWatch.ElapsedMilliseconds;

                    var watch = Stopwatch.StartNew();

                    _logger.LogInformation(
                        "AttemptStart shop={Shop} method={Method} urlHash={UrlHash} attempt={Attempt} durationMs={DurationMs} outcome={Outcome} totalAttempts={TotalAttempts}",
                        shop,
                        attempt.ShopProfile.Method,
                        attempt.UrlHash,
                        attempt.AttemptIndex,
                        0,
                        "started",
                        totalAttempts);

                    var parseResult = await executor.ExecuteAsync(
                        new CrawlExecutionContext
                        {
                            Attempt = attempt,
                            RetryPolicy = retryPolicy,
                            Timeout = timeout
                        },
                        cancellationToken);

                    watch.Stop();
                    attempt.DurationMs = watch.ElapsedMilliseconds;

                    lock (summary)
                    {
                        summary.TotalPages++;
                        if (parseResult.FetchResult.IsSuccess && parseResult.IsSuccess)
                        {
                            summary.SuccessCount++;
                        }
                        else
                        {
                            summary.FailureCount++;
                        }
                    }

                    onAttemptCompleted?.Invoke();

                    var key = (shop, attempt.ResultKey);
                    crawlResults[key] = parseResult;
                    await resultSink.OnAttemptCompletedAsync(plan, attempt, parseResult, cancellationToken);

                    _logger.LogInformation(
                        "AttemptEnd shop={Shop} method={Method} urlHash={UrlHash} attempt={Attempt} durationMs={DurationMs} outcome={Outcome} totalAttempts={TotalAttempts}",
                        shop,
                        attempt.ShopProfile.Method,
                        attempt.UrlHash,
                        attempt.AttemptIndex,
                        watch.ElapsedMilliseconds,
                        ResolveOutcome(parseResult),
                        totalAttempts);
                }, cancellationToken));
            }

            await Task.WhenAll(tasks);
            crawlWatch.Stop();

            _logger.LogInformation(
                "CrawlEnd shop={Shop} method={Method} urlHash={UrlHash} attempt={Attempt} durationMs={DurationMs} outcome={Outcome} totalAttempts={TotalAttempts} success={Success} failed={Failed}",
                shop,
                method,
                string.Empty,
                totalAttempts,
                crawlWatch.ElapsedMilliseconds,
                "completed",
                totalAttempts,
                summary.SuccessCount,
                summary.FailureCount);
            return summary;
        }

        private static bool ShouldCrawl(CrawlAttempt attempt)
        {
            return attempt.ShouldCrawl && attempt.ShopProfile.IsActive;
        }

        private TimeSpan ResolveAttemptTimeout()
        {
            var seconds = _settings.AttemptTimeoutSeconds;
            if (seconds <= 0)
            {
                seconds = 60;
            }

            return TimeSpan.FromSeconds(seconds);
        }

        private static RetryPolicyOptions BuildRetryOptions(CrawlerOptions? options, RetryPolicyOptions defaults)
        {
            var resolved = new RetryPolicyOptions
            {
                MaxAttempts = defaults.MaxAttempts,
                BaseDelayMs = defaults.BaseDelayMs,
                MaxDelayMs = defaults.MaxDelayMs,
                JitterMs = defaults.JitterMs
            };

            if (options != null && options.RepeatCount > 0)
            {
                resolved.MaxAttempts = options.RepeatCount;
            }

            return resolved;
        }

        private static int? ResolveMinDelayMs(CrawlSource source, CrawlerOptions? options)
        {
            if (source == CrawlSource.Fixtures)
            {
                return 0;
            }

            if (options == null)
            {
                return null;
            }

            if (options.Delay <= 0)
            {
                return 0;
            }

            return (int)(options.Delay * 1000);
        }

        private static int? ResolveMaxConcurrency(CrawlSource source, CrawlerOptions? options)
        {
            if (source == CrawlSource.Fixtures)
            {
                return 1;
            }

            if (options == null || options.BatchSizeForRunTasks <= 0)
            {
                return null;
            }

            return options.BatchSizeForRunTasks;
        }

        private static string ResolveOutcome(CrawlParseResult parseResult)
        {
            if (!parseResult.FetchResult.IsSuccess)
            {
                return parseResult.FetchResult.ErrorType.ToString();
            }

            if (!parseResult.IsSuccess)
            {
                return "parse-failed";
            }

            return "success";
        }
    }
}
