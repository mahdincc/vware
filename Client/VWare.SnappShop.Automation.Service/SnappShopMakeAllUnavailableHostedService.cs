using System;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace VWare.SnappShop.Automation.Service;

public sealed class SnappShopMakeAllUnavailableHostedService : BackgroundService
{
    private readonly SnappShopMakeAllUnavailableJob _job;
    private readonly ILogger<SnappShopMakeAllUnavailableHostedService> _logger;
    private readonly IHostApplicationLifetime _lifetime;

    public SnappShopMakeAllUnavailableHostedService(
        SnappShopMakeAllUnavailableJob job,
        ILogger<SnappShopMakeAllUnavailableHostedService> logger,
        IHostApplicationLifetime lifetime)
    {
        _job = job ?? throw new ArgumentNullException(nameof(job));
        _logger = logger ?? throw new ArgumentNullException(nameof(logger));
        _lifetime = lifetime ?? throw new ArgumentNullException(nameof(lifetime));
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        _logger.LogInformation("Hosted service starting SnappShop make-unavailable job.");

        try
        {
            await _job.RunAsync(stoppingToken);
            _logger.LogInformation("SnappShop make-unavailable job finished successfully.");
        }
        catch (OperationCanceledException)
        {
            _logger.LogInformation("SnappShop make-unavailable job was canceled.");
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "SnappShop make-unavailable job failed.");
        }
        finally
        {
            _logger.LogInformation("Hosted service requesting shutdown.");
            _lifetime.StopApplication();
        }
    }
}
