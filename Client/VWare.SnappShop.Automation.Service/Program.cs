using System;
using System.IO;
using System.Text;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;
using Serilog;
using Serilog.Events;
using VWare.SnappShop.Client;
using VWare.SnappShop.Automation.Service.Options;

namespace VWare.SnappShop.Automation.Service;

public static class Program
{
    public static async Task Main(string[] args)
    {
        Console.OutputEncoding = Encoding.UTF8;
        Directory.SetCurrentDirectory(AppDomain.CurrentDomain.BaseDirectory);

        Log.Logger = new LoggerConfiguration()
            .MinimumLevel.Override("Microsoft.EntityFrameworkCore.Database.Command", LogEventLevel.Warning)
            .WriteTo.Console()
            .CreateBootstrapLogger();

        try
        {
            var builder = Host.CreateDefaultBuilder(args)
                .ConfigureAppConfiguration((context, config) =>
                {
                    var env = context.HostingEnvironment;
                    config.AddJsonFile("appsettings.json", optional: false, reloadOnChange: true)
                          .AddJsonFile($"appsettings.{env.EnvironmentName}.json", optional: true, reloadOnChange: true)
                          .AddEnvironmentVariables();
                })
                .ConfigureServices((context, services) =>
                {
                    var configuration = context.Configuration;

                    services.Configure<SnappShopClientOptions>(configuration.GetSection("Snappshop"));
                    services.Configure<SnappShopAutomationOptions>(configuration.GetSection("SnappShopAutomation"));

                    services.AddSingleton(sp => sp.GetRequiredService<IOptions<SnappShopClientOptions>>().Value);

                    services.AddSingleton<ISnappShopAuthProvider>(sp =>
                    {
                        var opts = sp.GetRequiredService<SnappShopClientOptions>();
                        var authModeRaw = configuration["Snappshop:AuthMode"];
                        var authMode = Enum.TryParse<SnappShopAuthMode>(authModeRaw, true, out var parsed)
                            ? parsed
                            : SnappShopAuthMode.TokenOnly;

                        return authMode switch
                        {
                            SnappShopAuthMode.OtpOnly => new SnappShopOtpAuthProvider(opts),
                            SnappShopAuthMode.TokenThenOtp => new SnappShopCompositeAuthProvider(
                                new SnappShopTokenAuthProvider(opts),
                                new SnappShopOtpAuthProvider(opts)),
                            _ => new SnappShopTokenAuthProvider(opts)
                        };
                    });

                    services.AddSingleton<SnappShopMakeAllUnavailableJob>();
                    services.AddHostedService<SnappShopMakeAllUnavailableHostedService>();
                })
                .UseSerilog((hostingContext, services, loggerConfiguration) =>
                {
                    var logFile = Path.Combine(AppContext.BaseDirectory, "logs", "snappshop-automation-.log");
                    loggerConfiguration
                        .ReadFrom.Configuration(hostingContext.Configuration)
                        .Enrich.FromLogContext()
                        .WriteTo.Console()
                        .WriteTo.File(
                            logFile,
                            rollingInterval: RollingInterval.Day,
                            retainedFileCountLimit: 14,
                            shared: true);
                })
                .UseWindowsService(config => { config.ServiceName = "V-Ware SnappShop Automation Service"; });

            var host = builder.Build();
            await host.RunAsync();
        }
        catch (Exception ex)
        {
            Log.Fatal(ex, "An unhandled exception occured during bootstrapping");
        }
        finally
        {
            Log.CloseAndFlush();
        }
    }
}
