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
        //private static string tt = "eyJ0eXAiOiJKV1QiLCJhbGciOiJSUzI1NiJ9.eyJhdWQiOiIxMDUiLCJqdGkiOiJmYzg2N2MzNGIxMDdkODE4M2RkMDAwODUxZDJlNWVhMGFmODdhNDU4OTFlNjAzY2I3NjdhYjU2MjUwMjQ0NDcxOTY3ZGNlM2M1MzRkOGRiZCIsImlhdCI6MTczOTg3MDY5OC4xMDI3MjcsIm5iZiI6MTczOTg3MDY5OC4xMDI3MjksImV4cCI6MTc0MDQ3NTQ5OC4wOTgyOCwic3ViIjoiMzA5NDU4Iiwic2NvcGVzIjpbInJvbGU6c2VsbGVyIl0sImF1dGhvcml6YXRpb25fZGV0YWlscyI6W3sidHlwZSI6InB1c2giLCJsb2NhdGlvbnMiOlsiY2x1c3RlcjoxMDUvdmhvc3Q6cHMvcXVldWU6bXF0dC0qL3JvdXRpbmcta2V5OnYtZ2VlYW56Il0sImFjdGlvbnMiOlsicmVhZCIsIndyaXRlIiwiY29uZmlndXJlIl19LHsidHlwZSI6InB1c2giLCJsb2NhdGlvbnMiOlsiY2x1c3RlcjoxMDUvdmhvc3Q6cHMvZXhjaGFuZ2U6YW1xLnRvcGljL3JvdXRpbmcta2V5OnYtZ2VlYW56Il0sImFjdGlvbnMiOlsicmVhZCJdfV19.m-PxE_Z_WSBSJbZlnZKJmSYIgW68YkDB3PYoMVZJFwV3Icx-2loe_dwfdmrSjVD-At1PHSEtdJfY7bBwayurIF8v0FPoVBo1brBq5gHGXEpPmNanKskWAiyeLoMWTPCs0bEonFUes1J91mi6tpouP4VhpJmRz5Q4swrGo6xRGN9I63Q2b2iBw_0pD9aVM_4Fb0ERAJxVwt6IJMQwWdl_6lPPLicjkC1jbSzuFoE5uvSk5RO6uFIKyndzJqPpyxdsnXwXqYuyR50cfCxnLZpBk1mATnNmYjJVgatmGw0NrwPSNo21dIuUYoLh9Fyf2NxNWWmc_VAjmxtU4ydWHhapfmVOETk5vvT6GGXbHjffa75JIek3u4Kde5Rjvj2oSbmQnkisENoOvEHbttZIgL7r6trGwg9u4MrzPC77G8Geh82yvNHZMA3rUffsXnPys5pvJvdsImBKNCHDYQRO3nrLtHre5Uu4ENbMxcJzFa75Q4PKwGf24Z4zdnWvtuDiWiA9jfP6-whMlkMl4rz2vpeDNpWE0hrIiPpC5P3vgfrDgb5cDAKi3uX7Qjjq-g8gESCw7ra1nIGhyTqmNGyu3hFWgvYIEIQj5edhXO0wIrmP9_fjFDdXSO9hPaj2lDoaDU4XxH1XqAzzyaYUntyx6f9GPlYS1leZAlFqf65RkBZHlew";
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