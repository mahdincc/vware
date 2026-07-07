using System;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Domains.Enums;
using Domains.Models.Calculator;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using VWare.Crawler.Service.Domain;
using VWare.Crawler.Service.Interfaces;
using VWare.Crawler.Service.Sinks;
using VWare.Crawler.Service.Shops;

namespace VWare.Crawler.Service.Sources
{
    public sealed class FixtureInputSource : IInputSource
    {
        private readonly IOptionsMonitor<SettingsModel> _settingsMonitor;
        private readonly ShopRuntimeProfileResolver _profileResolver;
        private readonly CrawlResultSink _resultSink;
        private readonly ILogger<FixtureInputSource> _logger;

        public FixtureInputSource(
            IOptionsMonitor<SettingsModel> settingsMonitor,
            ShopRuntimeProfileResolver profileResolver,
            CrawlResultSink resultSink,
            ILogger<FixtureInputSource> logger)
        {
            _settingsMonitor = settingsMonitor;
            _profileResolver = profileResolver;
            _resultSink = resultSink;
            _logger = logger;
        }

        public CrawlSource Source => CrawlSource.Fixtures;

        public Task<CrawlPlan> BuildPlanAsync(CrawlRunRequest request, CancellationToken cancellationToken)
        {
            if (!request.ShopFilter.HasValue)
            {
                _logger.LogError("Fixtures source requires --shop.");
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

            var targets = FixtureCatalog.LoadTargets(request.FixturesPath ?? string.Empty, request.ShopFilter.Value, request.Max);
            if (targets.Count == 0)
            {
                _logger.LogWarning("No fixture targets resolved for {Shop}.", request.ShopFilter);
            }

            var attempts = targets.Select(target => new CrawlAttempt
            {
                Target = target,
                ShopProfile = profile,
                NormalizedLink = target.Url,
                ShouldCrawl = true,
                UrlHash = CrawlAttempt.ComputeUrlHash(target.Url)
            }).ToList();

            return Task.FromResult(new CrawlPlan
            {
                Request = request,
                Attempts = attempts,
                ResultSink = _resultSink
            });
        }
    }
}
