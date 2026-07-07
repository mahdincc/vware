using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Domains.Enums;
using Domains.Models.Calculator;
using GiliX.Common;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using VWare.Crawler.Service.Domain;
using VWare.Crawler.Service.Interfaces;
using VWare.Crawler.Service.Sinks;
using VWare.Crawler.Service.Shops;

namespace VWare.Crawler.Service.Sources
{
    public sealed class SeedInputSource : IInputSource
    {
        private readonly IOptionsMonitor<SettingsModel> _settingsMonitor;
        private readonly ShopRuntimeProfileResolver _profileResolver;
        private readonly CrawlResultSink _resultSink;
        private readonly ILogger<SeedInputSource> _logger;

        public SeedInputSource(
            IOptionsMonitor<SettingsModel> settingsMonitor,
            ShopRuntimeProfileResolver profileResolver,
            CrawlResultSink resultSink,
            ILogger<SeedInputSource> logger)
        {
            _settingsMonitor = settingsMonitor;
            _profileResolver = profileResolver;
            _resultSink = resultSink;
            _logger = logger;
        }

        public CrawlSource Source => CrawlSource.Seeds;

        public Task<CrawlPlan> BuildPlanAsync(CrawlRunRequest request, CancellationToken cancellationToken)
        {
            if (!request.ShopFilter.HasValue)
            {
                _logger.LogError("Seeds source requires --shop.");
                return Task.FromResult(new CrawlPlan
                {
                    Request = request,
                    Attempts = Array.Empty<CrawlAttempt>(),
                    ResultSink = _resultSink
                });
            }

            var settings = _settingsMonitor.CurrentValue;
            if (settings == null)
            {
                _logger.LogError("SettingsModel is not configured; aborting run.");
                return Task.FromResult(new CrawlPlan
                {
                    Request = request,
                    Attempts = Array.Empty<CrawlAttempt>(),
                    ResultSink = _resultSink
                });
            }

            var profiles = _profileResolver.Build(settings);
            if (!profiles.TryGetValue(request.ShopFilter.Value, out var profile))
            {
                _logger.LogError("No runtime profile configured for shop {Shop}.", request.ShopFilter);
                return Task.FromResult(new CrawlPlan
                {
                    Request = request,
                    Attempts = Array.Empty<CrawlAttempt>(),
                    ResultSink = _resultSink
                });
            }

            var seeds = request.Seeds ?? Array.Empty<string>();
            if (seeds.Count == 0)
            {
                _logger.LogWarning("No seeds provided for shop {Shop}.", request.ShopFilter);
            }

            var targets = new List<CrawlTarget>();
            foreach (var seed in seeds)
            {
                if (string.IsNullOrWhiteSpace(seed))
                {
                    continue;
                }

                var normalized = seed.UrlCorrection() ?? seed.Trim();
                if (!Uri.TryCreate(normalized, UriKind.Absolute, out var uri) ||
                    (uri.Scheme != Uri.UriSchemeHttp && uri.Scheme != Uri.UriSchemeHttps))
                {
                    _logger.LogWarning("Skipping invalid seed URL for {Shop}: {Url}", request.ShopFilter, seed);
                    continue;
                }

                targets.Add(new CrawlTarget
                {
                    Shop = request.ShopFilter.Value,
                    Url = normalized,
                    UrlKind = CrawlUrlKind.Product
                });
            }

            var attempts = targets
                .Take(Math.Max(request.Max, 1))
                .Select(target => new CrawlAttempt
                {
                    Target = target,
                    ShopProfile = profile,
                    NormalizedLink = target.Url,
                    ShouldCrawl = true,
                    UrlHash = CrawlAttempt.ComputeUrlHash(target.Url)
                })
                .ToList();

            return Task.FromResult(new CrawlPlan
            {
                Request = request,
                Attempts = attempts,
                ResultSink = _resultSink
            });
        }
    }
}
