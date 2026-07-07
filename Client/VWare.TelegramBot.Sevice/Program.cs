using Serilog;
using VWare.TelegramBot.Service.Model;
using VWare.TelegramBot.Service.Services;
using VWare.TelegramBot.Service.Handlers;
using VWare.TelegramBot.Service;
using System.Text.RegularExpressions;
using VWare.TelegramBot.Service.Infrastructure;
using VWare.TelegramBot.Service.Cache;
using VWare.TelegramBot.Service.Helper;

namespace VWare.TelegramBot.Sevice
{
    public class Program
    {
        //private static string tt = "REPLACE_WITH_ENV_TOKEN";
        public static async Task Main(string[] args)
        {
            //Core core = new Core();
            //var r = await core.DisableAllAsync(tt, "q7eWZN");

            Directory.SetCurrentDirectory(AppDomain.CurrentDomain.BaseDirectory);

            Log.Logger = new LoggerConfiguration()
                .WriteTo.Console()
                .CreateBootstrapLogger();
            try
            {

                IHost host =
                   Host.CreateDefaultBuilder(args)
                   .ConfigureAppConfiguration((context, config) =>
                   {
                       config.AddJsonFile("appsettings.json", optional: true, reloadOnChange: true);
                   })
                   .ConfigureServices((context, services) =>
                   {
                       services.AddSingleton(typeof(GoogleSheetsHelper));
                       services.AddSingleton<GoogleSheet>();
                       services.AddSingleton<CacheService>();
                       services.Configure<SettingsModel>(context.Configuration.GetSection("Settings"));
                       services.PostConfigure<SettingsModel>(options =>
                       {
                           var vendorId = context.Configuration.GetValue<string>("SnappShop:VendorId");
                           if (!string.IsNullOrWhiteSpace(vendorId))
                           {
                               options.ShopCode = vendorId!;
                           }
                       });
                       services.AddSingleton<IBotService, BotService>();
                       services.AddSingleton<IUpdateHandler, UpdateHandler>();
                       services.AddHostedService<TelegramBotWorker>();
                       services.AddSingleton<Core>();
                   })
                   .UseSerilog((hostingContext, services, loggerConfiguration) => loggerConfiguration
                       .ReadFrom.Configuration(hostingContext.Configuration))
                   .UseWindowsService(config =>
                   {
                       config.ServiceName = "V-Ware TelegramBot Service";
                   })
                   .Build();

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
}