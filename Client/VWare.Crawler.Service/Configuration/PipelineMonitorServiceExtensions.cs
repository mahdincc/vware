using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using VWare.Crawler.Service.Core.AI.PipelineMonitor;

namespace VWare.Crawler.Service.Configuration;

/// <summary>
/// Extension methods for registering Pipeline Monitor services.
/// متدهای افزودنی برای ثبت سرویس‌های مانیتورینگ پایپلاین
/// </summary>
public static class PipelineMonitorServiceExtensions
{
    /// <summary>
    /// Add Pipeline Monitor services to the DI container.
    /// افزودن سرویس‌های مانیتورینگ پایپلاین به DI
    /// </summary>
    public static IServiceCollection AddPipelineMonitor(
        this IServiceCollection services,
        IConfiguration configuration)
    {
        // Bind configuration
        services.Configure<PipelineMonitorOptions>(
            configuration.GetSection(PipelineMonitorOptions.SectionName));

        // Register the monitor service
        services.AddSingleton<IPipelineMonitor, PipelineMonitorService>();

        // Register background service for periodic analysis
        services.AddHostedService<PipelineMonitorBackgroundService>();

        return services;
    }
}
