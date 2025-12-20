using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Domains.Enums;
using Microsoft.Extensions.Logging;
using VWare.Crawler.Service.Domain;
using VWare.Crawler.Service.Interfaces;
using VWare.Crawler.Service.Sources;

namespace VWare.Crawler.Service.Execution
{
    public sealed class CrawlPipeline
    {
        private readonly InputSourceResolver _inputSources;
        private readonly IShopCrawler _shopCrawler;
        private readonly ILogger<CrawlPipeline> _logger;

        public CrawlPipeline(
            InputSourceResolver inputSources,
            IShopCrawler shopCrawler,
            ILogger<CrawlPipeline> logger)
        {
            _inputSources = inputSources;
            _shopCrawler = shopCrawler;
            _logger = logger;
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

            _logger.LogInformation(
                "CrawlStart source={Source} isSmoke={IsSmoke} effectiveSource={EffectiveSource} runId={RunId} max={Max} useDb={UseDb} shop={Shop} method={Method} urlHash={UrlHash} attempt={Attempt} durationMs={DurationMs} outcome={Outcome} attempts={AttemptCount} shops={ShopCount}",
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
                plan.Attempts.Select(a => a.Target.Shop).Distinct().Count());

            await plan.ResultSink.BeginRunAsync(plan, cancellationToken);

            foreach (var group in plan.Attempts.GroupBy(a => a.Target.Shop))
            {
                cancellationToken.ThrowIfCancellationRequested();
                var shopAttempts = group.ToList();
                var summary = await _shopCrawler.CrawlAsync(
                    group.Key,
                    shopAttempts,
                    plan,
                    crawlResults,
                    plan.ResultSink,
                    cancellationToken);

                summaries[group.Key] = summary;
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
