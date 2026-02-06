using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Domains.Enums;
using Microsoft.Extensions.Logging;
using VWare.Crawler.Service.Configuration;
using VWare.Crawler.Service.Domain;
using VWare.Crawler.Service.Infrastructure;
using VWare.Crawler.Service.Interfaces;
using VWare.Crawler.Service.Sources;

namespace VWare.Crawler.Service.Execution
{
    public sealed class CrawlPipeline
    {
        private readonly InputSourceResolver _inputSources;
        private readonly IShopCrawler _shopCrawler;
        private readonly ILogger<CrawlPipeline> _logger;
        private readonly CrawlerServiceSettings _settings;

        public CrawlPipeline(
            InputSourceResolver inputSources,
            IShopCrawler shopCrawler,
            ILogger<CrawlPipeline> logger,
            CrawlerServiceSettings settings)
        {
            _inputSources = inputSources;
            _shopCrawler = shopCrawler;
            _logger = logger;
            _settings = settings;
        }

        public async Task RunAsync(CrawlRunRequest request, CancellationToken cancellationToken)
        {
            var effectiveRequest = EnsureCorrelationId(request);
            using var scope = BeginCorrelationScope(effectiveRequest.CorrelationId!);

            var source = _inputSources.Resolve(effectiveRequest.Source);
            if (source == null)
            {
                _logger.LogError("No input source registered for {Source}.", effectiveRequest.Source);
                return;
            }

            var plan = await source.BuildPlanAsync(effectiveRequest, cancellationToken);
            if (plan.Attempts.Count == 0)
            {
                _logger.LogWarning("No crawl attempts resolved for source {Source}.", effectiveRequest.Source);
                return;
            }

            var watch = Stopwatch.StartNew();
            var crawlResults = new ConcurrentDictionary<(Shop Shop, string Link), CrawlParseResult>();
            var summaries = new ConcurrentDictionary<Shop, CrawlRunSummary>();

            var shopLabel = effectiveRequest.ShopFilter?.ToString() ?? "All";
            var methodLabel = ResolveMethodLabel(plan.Attempts);
            var effectiveSource = ResolveEffectiveSource(effectiveRequest, plan);
            var maxConcurrentShops = Math.Max(1, _settings.MaxConcurrentShops);

            _logger.LogInformation(
                "CrawlStart source={Source} isSmoke={IsSmoke} effectiveSource={EffectiveSource} runId={RunId} max={Max} useDb={UseDb} shop={Shop} method={Method} urlHash={UrlHash} attempt={Attempt} durationMs={DurationMs} outcome={Outcome} attempts={AttemptCount} shops={ShopCount} maxConcurrentShops={MaxConcurrentShops}",
                effectiveRequest.Source,
                effectiveRequest.IsSmokeRun,
                effectiveSource,
                effectiveRequest.RunId ?? string.Empty,
                effectiveRequest.Max,
                effectiveRequest.UseDb,
                shopLabel,
                methodLabel,
                string.Empty,
                plan.Attempts.Count,
                0,
                "started",
                plan.Attempts.Count,
                plan.Attempts.Select(a => a.Target.Shop).Distinct().Count(),
                maxConcurrentShops);

            await plan.ResultSink.BeginRunAsync(plan, cancellationToken);

            var shopGroups = plan.Attempts
                .GroupBy(a => a.Target.Shop)
                .Select(group => new
                {
                    Shop = group.Key,
                    Attempts = group.ToList()
                })
                .ToList();

            var gate = new SemaphoreSlim(maxConcurrentShops, maxConcurrentShops);
            var activeShops = 0;
            var shopTasks = new List<Task>();

            var totalAttempts = plan.Attempts.Count;
            var shopCount = shopGroups.Count;
            int completedAttempts = 0;
            _logger.LogInformation(
                "Crawling {TotalAttempts} items across {ShopCount} shops: {ShopList}",
                totalAttempts,
                shopCount,
                string.Join(", ", shopGroups.Select(g => $"{g.Shop}({g.Attempts.Count})")));
            using var crawlProgressBar = new ProgressBar();

            Action onAttemptCompleted = () =>
            {
                var completed = Interlocked.Increment(ref completedAttempts);
                crawlProgressBar.Report((double)completed / totalAttempts);
            };

            foreach (var shopGroup in shopGroups)
            {
                shopTasks.Add(RunShopGroupAsync(shopGroup.Shop, shopGroup.Attempts));
            }

            await Task.WhenAll(shopTasks);

            crawlProgressBar.Report(1.0);
            crawlProgressBar.Dispose();

            async Task RunShopGroupAsync(Shop shop, List<CrawlAttempt> attempts)
            {
                await gate.WaitAsync(cancellationToken);

                var newActive = Interlocked.Increment(ref activeShops);
                var stopwatch = Stopwatch.StartNew();
                _logger.LogInformation(
                    "ShopRunStart shop={Shop} activeShops={ActiveShops}/{MaxConcurrentShops} attempts={AttemptCount}",
                    shop,
                    newActive,
                    maxConcurrentShops,
                    attempts.Count);

                try
                {
                    var summary = await _shopCrawler.CrawlAsync(
                        shop,
                        attempts,
                        plan,
                        crawlResults,
                        plan.ResultSink,
                        cancellationToken,
                        onAttemptCompleted);

                    summaries[shop] = summary;
                }
                finally
                {
                    stopwatch.Stop();
                    var remaining = Interlocked.Decrement(ref activeShops);
                    _logger.LogInformation(
                        "ShopRunEnd shop={Shop} activeShops={ActiveShops}/{MaxConcurrentShops} durationMs={DurationMs}",
                        shop,
                        remaining,
                        maxConcurrentShops,
                        stopwatch.ElapsedMilliseconds);

                    gate.Release();
                }
            }

            await plan.ResultSink.EndRunAsync(plan, crawlResults, summaries, cancellationToken);

            watch.Stop();
            var outcome = SummarizeCrawlResults(crawlResults);
            var aggregate = new CrawlRunSummary
            {
                TotalPages = summaries.Values.Sum(s => s.TotalPages),
                SuccessCount = summaries.Values.Sum(s => s.SuccessCount),
                FailureCount = summaries.Values.Sum(s => s.FailureCount)
            };

            _logger.LogInformation(
                "Crawl complete in {DurationMinutes:F1} min — OK: {Ok}, Failed: {Failed}, Timeout: {Timeout}",
                watch.Elapsed.TotalMinutes,
                outcome.Ok,
                outcome.Failed,
                outcome.Timeout);

            _logger.LogInformation(
                "CrawlEnd source={Source} shop={Shop} method={Method} urlHash={UrlHash} attempt={Attempt} durationMs={DurationMs} outcome={Outcome} attempts={AttemptCount} ok={Ok} failed={Failed} timeout={Timeout} parseFailed={ParseFailed} http429={Http429} http5xx={Http5xx}",
                effectiveRequest.Source,
                shopLabel,
                methodLabel,
                string.Empty,
                plan.Attempts.Count,
                (long)watch.Elapsed.TotalMilliseconds,
                "completed",
                plan.Attempts.Count,
                outcome.Ok,
                outcome.Failed,
                outcome.Timeout,
                outcome.ParseFailed,
                outcome.Http429,
                outcome.Http5xx);
        }

        private IDisposable? BeginCorrelationScope(string correlationId)
        {
            return _logger.BeginScope(new Dictionary<string, object>
            {
                ["CorrelationId"] = correlationId
            });
        }

        private static CrawlRunRequest EnsureCorrelationId(CrawlRunRequest request)
        {
            if (!string.IsNullOrWhiteSpace(request.CorrelationId))
            {
                return request;
            }

            return new CrawlRunRequest
            {
                Source = request.Source,
                ShopFilter = request.ShopFilter,
                Max = request.Max,
                Variants = request.Variants,
                UseDb = request.UseDb,
                OutputPath = request.OutputPath,
                FixturesPath = request.FixturesPath,
                ConnectionString = request.ConnectionString,
                RunKey = request.RunKey,
                Seeds = request.Seeds,
                CorrelationId = Guid.NewGuid().ToString("N"),
                RunId = request.RunId,
                Environment = request.Environment,
                IsSmokeRun = request.IsSmokeRun
            };
        }

        private static string ResolveEffectiveSource(CrawlRunRequest request, CrawlPlan plan)
        {
            if (request.IsSmokeRun)
            {
                return "Smoke";
            }

            return request.Source switch
            {
                CrawlSource.Fixtures => "Fixture",
                CrawlSource.Seeds => "Seed",
                _ => plan.Attempts.Any(a => a.RobotSheetContext != null) ? "GoogleSheet" : "Live"
            };
        }

        private static CrawlOutcomeSummary SummarizeCrawlResults(
            IReadOnlyDictionary<(Shop Shop, string Link), CrawlParseResult> crawlResults)
        {
            var ok = 0;
            var failed = 0;
            var timeout = 0;
            var parseFailed = 0;
            var http429 = 0;
            var http5xx = 0;

            foreach (var result in crawlResults.Values)
            {
                if (!result.FetchResult.IsSuccess)
                {
                    failed++;
                    if (result.FetchResult.ErrorType == CrawlErrorType.Timeout)
                    {
                        timeout++;
                    }

                    if (result.FetchResult.ErrorType == CrawlErrorType.Http &&
                        result.FetchResult.HttpStatusCode.HasValue)
                    {
                        var code = result.FetchResult.HttpStatusCode.Value;
                        if (code == 429)
                        {
                            http429++;
                        }
                        else if (code >= 500 && code <= 599)
                        {
                            http5xx++;
                        }
                    }

                    continue;
                }

                if (!result.IsSuccess)
                {
                    parseFailed++;
                    failed++;
                    continue;
                }

                ok++;
            }

            return new CrawlOutcomeSummary(
                crawlResults.Count,
                ok,
                failed,
                timeout,
                parseFailed,
                http429,
                http5xx);
        }

        private sealed record CrawlOutcomeSummary(
            int Total,
            int Ok,
            int Failed,
            int Timeout,
            int ParseFailed,
            int Http429,
            int Http5xx);

        private static string ResolveMethodLabel(IReadOnlyList<CrawlAttempt> attempts)
        {
            var methods = attempts
                .Select(a => a.ShopProfile.Method.ToString())
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .ToList();

            if (methods.Count == 1)
            {
                return methods[0];
            }

            return "mixed";
        }
    }
}
