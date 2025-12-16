using Application.Persistence;
using Domains.Models.Calculator;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Serilog;
using VWare.Calculator.Service.Cache;
using VWare.Calculator.Service.Helper;
using VWare.Calculator.Service.Infrastructure;

namespace VWare.Calculator.Service
{
    public class Program
    {
        public static async Task Main(string[] args)
        {
            Console.OutputEncoding = System.Text.Encoding.UTF8;
            Directory.SetCurrentDirectory(AppDomain.CurrentDomain.BaseDirectory);

            Log.Logger = new LoggerConfiguration()
                .MinimumLevel.Override("Microsoft.EntityFrameworkCore.Database.Command", Serilog.Events.LogEventLevel.Warning)
                .WriteTo.Console()
                .CreateBootstrapLogger();

            try
            {
                IHost app =
                    Host.CreateDefaultBuilder(args)
                    .ConfigureAppConfiguration((context, config) =>
                    {
                        //config.AddJsonFile("appsettings.json", optional: false, reloadOnChange: true);
                        var env = context.HostingEnvironment;

                        config.AddJsonFile("appsettings.json", optional: false, reloadOnChange: true)
                              .AddJsonFile($"appsettings.{env.EnvironmentName}.json", optional: true, reloadOnChange: true)
                              .AddEnvironmentVariables();
                        //Console.WriteLine(env.EnvironmentName);
                    })
                    .ConfigureServices((context, services) =>
                    {
                        //var connectionString = context.Configuration.GetConnectionString("DefaultConnection");
                        //Console.WriteLine(connectionString);

                        services.AddDbContext<ApplicationDbContext>(options =>
                        {
                            var connectionString = context.Configuration.GetConnectionString("DefaultConnection");
                            options
                                .UseLazyLoadingProxies()
                                .UseSqlServer(connectionString);
                        });

                        services.AddHostedService<Worker>();
                        services.AddSingleton<CacheService>();
                        services.AddSingleton(typeof(GoogleSheetsHelper));
                        services.Configure<SettingsModel>(context.Configuration.GetSection("Settings"));
                        services.AddSingleton<GoogleSheet>();
                        services.AddSingleton<Core>();
                        //services.AddScoped<Core>();
                        services.AddSingleton<Price>();
                        services.AddSingleton<Excel>();
                        services.AddSingleton<DbService>();
                    })
                    .UseSerilog((hostingContext, services, loggerConfiguration) =>
                    {
                        loggerConfiguration
                            .ReadFrom.Configuration(hostingContext.Configuration) // ǐ� Serilog �� appsettings ��ϡ ��� �����
                            .Enrich.FromLogContext()
                            .WriteTo.Console()
                            .WriteTo.File(
                                Path.Combine(AppContext.BaseDirectory, "logs", "calculator-.log"),
                                rollingInterval: RollingInterval.Day,
                                retainedFileCountLimit: 14,
                                shared: true
                            );
                    })

                     .UseWindowsService(config =>
                     {
                         config.ServiceName = "V-Ware Calculator Service";
                     })
                    .Build();

                var configuration = app.Services.GetRequiredService<IConfiguration>();
                if (configuration.GetValue<bool>("Settings:EnableAutomaticDatabaseMigration"))
                {
                    try
                    {
                        using var scope = app.Services.CreateScope();
                        var dbContext = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
                        Log.Information("Calculator: Applying automatic database migrations.");
                        await dbContext.Database.MigrateAsync();
                    }
                    catch (Exception ex)
                    {
                        Log.Error(ex, "Calculator: Automatic database migration failed.");
                        throw;
                    }
                }

                await app.RunAsync();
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
}


