using Telegram.Bot;

namespace TelegramBotAllButtons;

public class BotService
{
    public TelegramBotClient Client { get; }

    public BotService()
    {
        // Replace with your bot token
        string token = "8015661060:AAH6y_KklYCNsH5q9EJYY7tKMizCCdXXeh8";
        Client = new TelegramBotClient(token);
    }

    [Obsolete]
    public async Task InitializeAsync()
    {
        Console.WriteLine("Bot initialized.");

        // Set commands
        await Client.SetMyCommandsAsync(new[]
        {
            new Telegram.Bot.Types.BotCommand { Command = "start", Description = "Show main menu" },
            new Telegram.Bot.Types.BotCommand { Command = "menu", Description = "Show button options" },
            new Telegram.Bot.Types.BotCommand { Command = "persistentkeyboard", Description = "Persistent Keyboard" },
            new Telegram.Bot.Types.BotCommand { Command = "forcereply", Description = "Force Reply" }
        });
    }
}
