using System;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using VWare.Crawler.Service.Domain;
using VWare.Crawler.Service.Interfaces;
using VWare.Crawler.Service.Orchestration;
using VWare.Crawler.Service.Persistence;

namespace VWare.Crawler.Service
{
    public sealed class CrawlerWorker : BackgroundService
    {
        private readonly IServiceProvider _services;
        private readonly CrawlerOrchestrator _orchestrator;
        private readonly CrawlRequest _request;
        private readonly IHostApplicationLifetime _lifetime;
        private readonly ILogger<CrawlerWorker> _logger;

        public CrawlerWorker(
            IServiceProvider services,
            CrawlerOrchestrator orchestrator,
            CrawlRequest request,
            IHostApplicationLifetime lifetime,
            ILogger<CrawlerWorker> logger)
        {
            _services = services;
            _orchestrator = orchestrator;
            _request = request;
            _lifetime = lifetime;
            _logger = logger;
        }

        protected override async Task ExecuteAsync(CancellationToken stoppingToken)
        {
            await using var scope = _services.CreateAsyncScope();
            var repository = _request.UseDb
                ? scope.ServiceProvider.GetRequiredService<ICrawlRepository>()
                : NullCrawlRepository.Instance;

            var writer = CreateWriter(_request.OutputPath);
            var qaExporter = scope.ServiceProvider.GetRequiredService<ICrawlerQaExporter>();

            _logger.LogInformation(
                "Crawler run starting. Shop={Shop} Source={Source} Max={Max} UseDb={UseDb}",
                _request.Shop,
                _request.Source,
                _request.Max,
                _request.UseDb);

            try
            {
                await _orchestrator.RunAsync(_request, repository, writer, qaExporter, stoppingToken);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Crawler run failed.");
            }
            finally
            {
                if (writer is IAsyncDisposable asyncDisposable)
                {
                    await asyncDisposable.DisposeAsync();
                }

                _lifetime.StopApplication();
            }
        }

        private static ICrawlResultWriter CreateWriter(string? outputPath)
        {
            if (string.IsNullOrWhiteSpace(outputPath))
            {
                return NullResultWriter.Instance;
            }

            var resolved = Path.GetFullPath(outputPath);
            return new JsonlResultWriter(resolved);
        }
    }
}
