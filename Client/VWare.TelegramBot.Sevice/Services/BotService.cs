using Telegram.Bot;
using Telegram.Bot.Polling;
using Telegram.Bot.Types.Enums;
using Telegram.Bot.Types;
using VWare.TelegramBot.Service.Model;
using Microsoft.Extensions.Options;
using Serilog;
using VWare.TelegramBot.Service.Base;
using VWare.TelegramBot.Service.Cache;

namespace VWare.TelegramBot.Service.Services
{
    public class BotService : BaseClass , IBotService
    {
        #region Fields and Variables
        private readonly IOptionsMonitor<SettingsModel> _settingsMonitor;
        private SettingsModel _settings
        {
            get
            {
                return _settingsMonitor.CurrentValue;
            }
            set;
        }
        private static readonly Serilog.ILogger _logger = Log.ForContext<BotService>();
        private readonly CacheService _cache;

        public TelegramBotClient Client { get; }

        private CancellationTokenSource _cts;
        #endregion

        #region Constructor
        public BotService(IOptionsMonitor<SettingsModel> settingsMonitor, CacheService cache)
        {
            _settingsMonitor = settingsMonitor;
            _cache = cache;
            Client = new TelegramBotClient(_settings!.Token);
        }
        #endregion

        [Obsolete]
        public async Task InitializeAsync()
        {
            try
            {
                var commands = new[]
                {
                    new BotCommand { Command = "login", Description = "Login" },
                };

                await Client.SetMyCommandsAsync(commands);
                Console.WriteLine("Persistent menu commands registered.");
            }
            catch (Exception ex)
            {
                var msg = ex.Message;
                if (ex.InnerException != null && !string.IsNullOrEmpty(ex.InnerException.Message))
                {
                    msg += $", Inner: {ex.InnerException.Message}";
                }
                _logger.Error($"{GetThis()}: {msg}");
            }
        }

        public void StartReceiving(
            Func<ITelegramBotClient, Update, CancellationToken, Task> updateHandler,
            Func<ITelegramBotClient, Exception, CancellationToken, Task> errorHandler)
        {
            try
            {
                _cts = new CancellationTokenSource();
                Client.StartReceiving(
                    updateHandler: updateHandler,
                    errorHandler: errorHandler,
                    receiverOptions: new ReceiverOptions { AllowedUpdates = Array.Empty<UpdateType>() },
                    cancellationToken: _cts.Token
                );
            }
            catch (Exception ex)
            {
                var msg = ex.Message;
                if (ex.InnerException != null && !string.IsNullOrEmpty(ex.InnerException.Message))
                {
                    msg += $", Inner: {ex.InnerException.Message}";
                }
                _logger.Error($"{GetThis()}: {msg}");
            }
        }

        public void StopReceiving()
        {
            _cts?.Cancel();
        }
    }
}
