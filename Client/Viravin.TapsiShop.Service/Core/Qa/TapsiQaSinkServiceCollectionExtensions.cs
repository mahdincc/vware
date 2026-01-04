using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Serilog;
using Viravin.TapsiShop.Service.Options;

namespace Viravin.TapsiShop.Service.Core.Qa;

/// <summary>
/// Extension methods for registering TapsiQaSink in DI.
/// </summary>
public static class TapsiQaSinkServiceCollectionExtensions
{
    private static readonly Serilog.ILogger _logger = Log.ForContext(typeof(TapsiQaSinkServiceCollectionExtensions));

    /// <summary>
    /// Registers the TapsiQaSink with proper enabled/disabled switch.
    ///
    /// When enabled and credentials are available: uses GoogleSheets sink.
    /// When disabled or credentials missing: uses NoOp sink.
    /// </summary>
    public static IServiceCollection AddTapsiQaSink(
        this IServiceCollection services,
        IConfiguration configuration)
    {
        // 1. Register options
        services.Configure<TapsiQaSheetOptions>(configuration.GetSection("TapsiQaSheet"));

        // 2. Register the sink with factory pattern for enabled switch
        services.AddSingleton<ITapsiQaSink>(sp =>
        {
            var options = sp.GetRequiredService<IOptions<TapsiQaSheetOptions>>().Value;

            // Hard kill-switch
            if (!options.Enabled)
            {
                _logger.Information("TapsiQaSink: Disabled by configuration (TapsiQaSheet:Enabled=false)");
                return new NoOpTapsiQaSink();
            }

            // Check credentials availability
            var credPath = options.CredentialsPath ?? GetDefaultCredentialsPath();
            if (string.IsNullOrWhiteSpace(credPath) || !File.Exists(credPath))
            {
                _logger.Warning(
                    "TapsiQaSink: Credentials not found at '{Path}'. Using NoOp sink. " +
                    "Set TapsiQaSheet:CredentialsPath or place credentials file in expected location.",
                    credPath);
                return new NoOpTapsiQaSink();
            }

            // Create real Google Sheets sink
            _logger.Information("TapsiQaSink: Enabled. Using Google Sheets sink with credentials from '{Path}'", credPath);
            return ActivatorUtilities.CreateInstance<TapsiGoogleSheetsQaSink>(sp);
        });

        return services;
    }

    /// <summary>
    /// Registers the TapsiQaSink for testing with explicit sink instance.
    /// </summary>
    public static IServiceCollection AddTapsiQaSink(
        this IServiceCollection services,
        ITapsiQaSink sink)
    {
        services.AddSingleton(sink);
        return services;
    }

    private static string GetDefaultCredentialsPath()
    {
        var paths = new[]
        {
            @"D:\Games\V Ware\codex\VWare\Client\VWare.SnappShop.Service\credentials\vware-gsheet-integration-2a92b1ad3771.json",
            Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "google-credentials.json"),
            Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "credentials", "vware-gsheet-integration-2a92b1ad3771.json"),
            @"D:\Games\V Ware\codex\VWare\Data\google-credentials.json"
        };

        return paths.FirstOrDefault(File.Exists) ?? paths[0];
    }
}
