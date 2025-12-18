using System;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using VWare.Crawler.Service.Domain;
using VWare.Crawler.Service.Orchestration;

namespace VWare.Crawler.Service
{
    public sealed class RobotSheetWorker : BackgroundService
    {
        private readonly IServiceProvider _services;
        private readonly RobotSheetRunRequest _request;
        private readonly IHostApplicationLifetime _lifetime;
        private readonly ILogger<RobotSheetWorker> _logger;

        public RobotSheetWorker(
            IServiceProvider services,
            RobotSheetRunRequest request,
            IHostApplicationLifetime lifetime,
            ILogger<RobotSheetWorker> logger)
        {
            _services = services;
            _request = request;
            _lifetime = lifetime;
            _logger = logger;
        }

        protected override async Task ExecuteAsync(CancellationToken stoppingToken)
        {
            await using var scope = _services.CreateAsyncScope();
            var crawler = scope.ServiceProvider.GetRequiredService<RobotSheetCrawler>();

            _logger.LogInformation(
                "Robot sheet crawler run starting. ShopFilter={Shop} MaxRows={MaxRows} UseDb={UseDb}",
                _request.ShopFilter,
                _request.MaxRows,
                _request.UseDb);

            try
            {
                await crawler.RunAsync(_request, stoppingToken);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Robot sheet crawler run failed.");
            }
            finally
            {
                _lifetime.StopApplication();
            }
        }
    }
}
