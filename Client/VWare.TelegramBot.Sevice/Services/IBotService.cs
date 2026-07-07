using Telegram.Bot;
using Telegram.Bot.Types;

namespace VWare.TelegramBot.Service.Services
{
    public interface IBotService
    {
        TelegramBotClient Client { get; }
        Task InitializeAsync();
        void StartReceiving(Func<ITelegramBotClient, Update, CancellationToken, Task> updateHandler,
                            Func<ITelegramBotClient, Exception, CancellationToken, Task> errorHandler);
        void StopReceiving();
    }
}
