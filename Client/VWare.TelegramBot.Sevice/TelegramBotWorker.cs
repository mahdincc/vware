using VWare.TelegramBot.Service.Handlers;
using VWare.TelegramBot.Service.Services;

namespace VWare.TelegramBot.Service;

public class TelegramBotWorker : BackgroundService
{
    private readonly IBotService _botService;
    private readonly IUpdateHandler _updateHandler;

    public TelegramBotWorker(IBotService botService, IUpdateHandler updateHandler)
    {
        _botService = botService;
        _updateHandler = updateHandler;
    }

    [Obsolete]
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        Console.WriteLine("Initializing Telegram Bot Service...");

        await _botService.InitializeAsync();

        _botService.StartReceiving(
            updateHandler: _updateHandler.HandleUpdateAsync,
            errorHandler: _updateHandler.HandleErrorAsync
        );

        Console.WriteLine("Telegram Bot is running. Press Ctrl+C to stop.");

    }

    public override async Task StopAsync(CancellationToken cancellationToken)
    {
        Console.WriteLine("Stopping Telegram Bot Service...");
        _botService.StopReceiving();
        await base.StopAsync(cancellationToken);
    }
}

