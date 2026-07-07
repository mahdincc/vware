using System;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using VWare.Crawler.Service.Domain;
using VWare.Crawler.Service.Execution;

namespace VWare.Crawler.Service
{
    public sealed class CrawlerWorker : BackgroundService
    {
        private readonly IServiceProvider _services;
        private readonly CrawlRunRequest _request;
        private readonly IHostApplicationLifetime _lifetime;
        private readonly ILogger<CrawlerWorker> _logger;

        public CrawlerWorker(
            IServiceProvider services,
            CrawlRunRequest request,
            IHostApplicationLifetime lifetime,
            ILogger<CrawlerWorker> logger)
        {
            _services = services;
            _request = request;
            _lifetime = lifetime;
            _logger = logger;
        }

        protected override async Task ExecuteAsync(CancellationToken stoppingToken)
        {
            await using var scope = _services.CreateAsyncScope();
            var effectiveSource = ResolveEffectiveSource(_request);
            _logger.LogInformation(
                "Crawler run starting. Source={Source} IsSmoke={IsSmoke} EffectiveSource={EffectiveSource} RunId={RunId} Max={Max} UseDb={UseDb}",
                _request.Source,
                _request.IsSmokeRun,
                effectiveSource,
                _request.RunId ?? string.Empty,
                _request.Max,
                _request.UseDb);

            try
            {
                var pipeline = scope.ServiceProvider.GetRequiredService<CrawlPipeline>();
                await pipeline.RunAsync(_request, stoppingToken);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Crawler run failed.");
            }
            finally
            {
                _lifetime.StopApplication();
            }
        }

        private static string ResolveEffectiveSource(CrawlRunRequest request)
        {
            if (request.IsSmokeRun)
            {
                return "Smoke";
            }

            return request.Source switch
            {
                CrawlSource.Fixtures => "Fixture",
                CrawlSource.Seeds => "Seed",
                _ => "GoogleSheet"
            };
        }
    }
}
