using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Crawler.Infrastructure.Policies;
using Crawler.Models.Shops;
using Crawler.Providers;
using Serilog;

namespace Crawler.Lab
{
    public sealed class KalamikLabRunner
    {
        private readonly KalamikProvider _provider;
        private readonly ILogger _logger;

        public KalamikLabRunner(KalamikProvider provider, ILogger logger)
        {
            _provider = provider;
            _logger = logger;
        }

        public async Task<IReadOnlyList<KalamikLabRequestResult>> RunAsync(
            KalamikLabRunOptions options,
            CancellationToken cancellationToken)
        {
            ArgumentNullException.ThrowIfNull(options);

            var queue = BuildQueue(options).ToList();
            if (queue.Count == 0)
            {
                return Array.Empty<KalamikLabRequestResult>();
            }

            var results = new List<KalamikLabRequestResult>(queue.Count);
            foreach (var (kind, url) in queue)
            {
                cancellationToken.ThrowIfCancellationRequested();
                var result = await ExecuteAsync(kind, url, cancellationToken);
                results.Add(result);
            }

            return results;
        }

        private IEnumerable<(KalamikUrlKind Kind, string Url)> BuildQueue(KalamikLabRunOptions options)
        {
            foreach (var url in options.WarmupUrls ?? Array.Empty<string>())
            {
                if (string.IsNullOrWhiteSpace(url))
                {
                    continue;
                }

                yield return (KalamikUrlKind.WarmUp, url.Trim());
            }

            foreach (var url in options.ListUrls ?? Array.Empty<string>())
            {
                if (string.IsNullOrWhiteSpace(url))
                {
                    continue;
                }

                yield return (KalamikUrlKind.List, url.Trim());
            }

            foreach (var url in options.ProductUrls ?? Array.Empty<string>())
            {
                if (string.IsNullOrWhiteSpace(url))
                {
                    continue;
                }

                yield return (KalamikUrlKind.Product, url.Trim());
            }
        }

        private async Task<KalamikLabRequestResult> ExecuteAsync(
            KalamikUrlKind kind,
            string url,
            CancellationToken cancellationToken)
        {
            var options = _provider.CreateRunOptions();
            var hostState = KalamikPolicy.Shared.CaptureHostState();
            var cookieReuse = _provider.HasReusableCookies;
            var stopwatch = Stopwatch.StartNew();
            KalamikCrawlResult crawl;

            if (kind == KalamikUrlKind.Product)
            {
                crawl = await _provider.CrawlProductCoreAsync(url, options, cancellationToken);
            }
            else
            {
                crawl = await _provider.CrawlWarmupAsync(url, kind, cancellationToken);
            }

            stopwatch.Stop();

            var outcome = MapOutcome(crawl);
            var price = crawl.Price.HasValue ? (decimal?)crawl.Price.Value : null;
            var hostStateLabel = hostState.State.ToString();
            var pause = hostState.RemainingPause;

            _logger.Information(
                "KalamikLab {Kind} outcome={Outcome} url={Url} durationMs={Duration} cookieReuse={CookieReuse} host={HostState} pauseMs={Pause} msg={Message}",
                kind,
                outcome,
                crawl.Url,
                stopwatch.ElapsedMilliseconds,
                cookieReuse,
                hostStateLabel,
                pause?.TotalMilliseconds ?? 0d,
                crawl.ErrorMessage);

            return new KalamikLabRequestResult
            {
                Url = crawl.Url,
                Kind = kind,
                Outcome = outcome,
                Timestamp = DateTimeOffset.UtcNow,
                Duration = stopwatch.Elapsed,
                CookieReuse = cookieReuse,
                HostState = hostStateLabel,
                HostPause = pause,
                Price = price,
                Available = crawl.Available,
                Message = crawl.ErrorMessage,
                ColorOptions = crawl.ColorOptions
            };
        }

        private static KalamikLabOutcomeType MapOutcome(KalamikCrawlResult crawl)
        {
            if (crawl.Status == KalamikCrawlStatus.ParseError &&
                !string.IsNullOrWhiteSpace(crawl.ErrorMessage) &&
                crawl.ErrorMessage.Contains("out of scope", StringComparison.OrdinalIgnoreCase))
            {
                return KalamikLabOutcomeType.OutOfScope;
            }

            return crawl.Status switch
            {
                KalamikCrawlStatus.Success => KalamikLabOutcomeType.Success,
                KalamikCrawlStatus.Captcha => KalamikLabOutcomeType.Captcha,
                KalamikCrawlStatus.Backoff => KalamikLabOutcomeType.Backoff,
                KalamikCrawlStatus.HttpError => KalamikLabOutcomeType.HttpError,
                KalamikCrawlStatus.ParseError => KalamikLabOutcomeType.ParseFail,
                _ => KalamikLabOutcomeType.NetworkError
            };
        }
    }
}
