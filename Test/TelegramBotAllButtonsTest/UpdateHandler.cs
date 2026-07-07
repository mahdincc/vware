using Telegram.Bot;
using Telegram.Bot.Exceptions;
using Telegram.Bot.Types;
using Telegram.Bot.Types.ReplyMarkups;

namespace TelegramBotAllButtons;

public class UpdateHandler
{
    public async Task HandleUpdateAsync(ITelegramBotClient botClient, Update update, CancellationToken cancellationToken)
    {
        if (update.Message is { Text: { } } message)
        {
            var chatId = message.Chat.Id;

            switch (message.Text)
            {
                case "/start":
                case "/menu":
                    await ShowMenu(botClient, chatId, cancellationToken);
                    break;

                case "/persistentkeyboard":
                    await ShowReplyKeyboard(botClient, chatId, cancellationToken);
                    break;

                case "/forcereply":
                    await ForceReply(botClient, chatId, cancellationToken);
                    break;
            }
        }
        else if (update.CallbackQuery is { } callback)
        {
            await HandleCallback(botClient, callback, cancellationToken);
        }
    }

    [Obsolete]
    private async Task ShowMenu(ITelegramBotClient botClient, long chatId, CancellationToken cancellationToken)
    {
        var inlineKeyboard = new InlineKeyboardMarkup(new[]
        {
            new[] { InlineKeyboardButton.WithCallbackData("Callback Button", "callback") },
            new[] { InlineKeyboardButton.WithUrl("Open Google", "https://www.google.com") },
            new[] { InlineKeyboardButton.WithSwitchInlineQuery("Search Inline", "query") },
            new[] { InlineKeyboardButton.WithSwitchInlineQueryCurrentChat("Search Inline Here", "query") },
            new[] { InlineKeyboardButton.WithWebApp("Web App", new WebAppInfo { Url = "https://www.viravin.com/" }) },
            new[] { InlineKeyboardButton.WithLoginUrl("Login", new LoginUrl { Url = "https://viravin.com/my-account/?action=login" }) }
        });

        await botClient.SendTextMessageAsync(
            chatId,
            "Choose a button type:",
            replyMarkup: inlineKeyboard,
            cancellationToken: cancellationToken
        );
    }

    [Obsolete]
    private async Task ShowReplyKeyboard(ITelegramBotClient botClient, long chatId, CancellationToken cancellationToken)
    {
        var replyKeyboard = new ReplyKeyboardMarkup(new[]
        {
            new[] { new KeyboardButton("Option 1"), new KeyboardButton("Option 2") },
            new[] { new KeyboardButton("Option 3") }
        })
        {
            ResizeKeyboard = true
        };

        await botClient.SendTextMessageAsync(
            chatId,
            "Here's a persistent reply keyboard. Choose an option:",
            replyMarkup: replyKeyboard,
            cancellationToken: cancellationToken
        );
    }

    [Obsolete]
    private async Task ForceReply(ITelegramBotClient botClient, long chatId, CancellationToken cancellationToken)
    {
        var forceReply = new ForceReplyMarkup { Selective = true };

        await botClient.SendTextMessageAsync(
            chatId,
            "Please reply to this message:",
            replyMarkup: forceReply,
            cancellationToken: cancellationToken
        );
    }

    [Obsolete]
    private async Task HandleCallback(ITelegramBotClient botClient, CallbackQuery callback, CancellationToken cancellationToken)
    {
        var chatId = callback.Message.Chat.Id;
        var data = callback.Data;

        switch (data)
        {
            case "callback":
                await botClient.SendTextMessageAsync(chatId, "You pressed the Callback Button!", cancellationToken: cancellationToken);
                break;

            default:
                await botClient.SendTextMessageAsync(chatId, "Unknown callback.", cancellationToken: cancellationToken);
                break;
        }
    }

    public Task HandleErrorAsync(ITelegramBotClient botClient, Exception exception, CancellationToken cancellationToken)
    {
        Console.WriteLine($"Error: {exception.Message}");
        return Task.CompletedTask;
    }
}
