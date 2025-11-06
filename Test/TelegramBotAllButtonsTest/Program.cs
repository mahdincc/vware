using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Telegram.Bot;
using TelegramBotAllButtons;

namespace TelegramBotAllButtonsTest
{
    public class Program
    {
        public static async Task Main(string[] args)
        {
            HostApplicationBuilder builder = Host.CreateApplicationBuilder(args);

            // Configure Telegram Bot
            builder.Services.AddSingleton<BotService>();
            builder.Services.AddSingleton<UpdateHandler>();
            builder.Services.AddHostedService<TelegramBotService>();

            var app = builder.Build();
            await app.RunAsync();
        }
    }
}
