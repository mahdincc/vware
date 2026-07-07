using Calculator.Time;
using Domains.Models.Calculator;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Serilog;
using Viravin.Calculator.Cache;
using Viravin.Calculator.Core;
using Viravin.Calculator.Helper;
using Viravin.Calculator.Infrastructure;

namespace Viravin.Calculator
{
    public class Program
    {
        public static async Task Main(string[] args)
        {
            Console.OutputEncoding = System.Text.Encoding.UTF8;
            Log.Logger = new LoggerConfiguration()
                .WriteTo.Console()
                .CreateBootstrapLogger();

            try
            {
                ConsoleKey input;
                do
                {
                    Console.Clear();
                    Console.WriteLine();
                    Console.Write("Welcome to ");
                    Console.BackgroundColor = ConsoleColor.Red;
                    Console.ForegroundColor = ConsoleColor.White;
                    Console.Write("VIRAVIN");
                    Console.ResetColor();
                    Console.Write(" Calculator App.");
                    Console.WriteLine();
                    Console.WriteLine();
                    Console.WriteLine("Are you sure you want to calculate prices?  (Yes/No)");
                    input = Console.ReadKey(true).Key;
                } while (input != ConsoleKey.Y && input != ConsoleKey.N);

                switch (input)
                {
                    case ConsoleKey.Y:
                        Console.WriteLine();
                        Console.WriteLine($"Start Process...");
                        Console.WriteLine();
                        await DoCalculateAsync(args);
                        break;
                    case ConsoleKey.N:
                        Environment.Exit(0);
                        break;
                }
            }
            catch (Exception ex)
            {
                Log.Fatal(ex, "An unhandled exception occured during bootstrapping");
            }
        }

        private static async Task DoCalculateAsync(string[] args)
        {
            Directory.SetCurrentDirectory(AppDomain.CurrentDomain.BaseDirectory);

            try
            {
                IHost app =
                    Host.CreateDefaultBuilder(args)
                    .ConfigureAppConfiguration((context, config) =>
                    {
                        config.AddJsonFile("appsettings.json", optional: false, reloadOnChange: true);
                    })
                    .ConfigureServices((context, services) =>
                    {
                        services.AddSingleton<CacheService>();
                        services.AddSingleton(typeof(GoogleSheetsHelper));
                        services.Configure<SettingsModel>(context.Configuration.GetSection("Settings"));

                        // AppClock: Central time service for Tehran business timezone
                        services.Configure<AppClockOptions>(context.Configuration.GetSection("AppClock"));
                        services.AddSingleton<IAppClock, AppClock>();

                        services.AddSingleton<GoogleSheet>();
                        services.AddSingleton<Worker>();
                        services.AddSingleton<Price>();
                        services.AddSingleton<Excel>();
                        //services.AddMemoryCache();
                        //services.AddSingleton<CacheManager>();
                    })
                    .UseSerilog((hostingContext, services, loggerConfiguration) => loggerConfiguration
                        .ReadFrom.Configuration(hostingContext.Configuration))
                    .Build();

                //app.Run();

                await app.Services.GetRequiredService<Worker>().StartAsync();
            }
            catch (Exception ex)
            {
                Log.Fatal(ex, "An unhandled exception occured during bootstrapping");
            }
            finally
            {
                Log.CloseAndFlush();
            }

            ConsoleKey input;
            Console.WriteLine();
            Console.WriteLine();
            Console.WriteLine("To exit, please press the \"Q\" key.");
            do
            {
                input = Console.ReadKey(true).Key;
            } while (input != ConsoleKey.Q);
            return;
        }
    }
} 
