using Telegram.Bot.Exceptions;
using Telegram.Bot.Types.Enums;
using Telegram.Bot.Types.ReplyMarkups;
using Telegram.Bot.Types;
using Telegram.Bot;
using VWare.TelegramBot.Service.Services;
using Serilog;
using VWare.TelegramBot.Service.Base;
using System.Collections.Concurrent;
using System.Text.RegularExpressions;
using VWare.TelegramBot.Service.Model;
using Microsoft.Extensions.Options;
using VWare.TelegramBot.Service.Infrastructure;
using VWare.TelegramBot.Service.Cache;
using System.Threading;
using static System.Net.Mime.MediaTypeNames;
using GiliX.Common;

namespace VWare.TelegramBot.Service.Handlers
{
    public class UpdateHandler : BaseClass, IUpdateHandler
    {
        #region Fields and Variables
        private readonly Core _core;
        private readonly CacheService _cache;
        private readonly IBotService _botService;
        private readonly IOptionsMonitor<SettingsModel> _settingsMonitor;
        private SettingsModel _settings
        {
            get
            {
                return _settingsMonitor.CurrentValue;
            }
            set;
        }
        private static readonly Serilog.ILogger _logger = Log.ForContext<UpdateHandler>();

        private static readonly ConcurrentDictionary<long, bool> WaitingForNumber = new();
        private static readonly ConcurrentDictionary<long, bool> WaitingForOtp = new();
        private static readonly ConcurrentDictionary<long, bool> WaitingForLink = new();
        private static readonly ConcurrentDictionary<long, string> PhoneNumber = new();

        private static readonly ConcurrentDictionary<string, string> UserToken = new();
        #endregion

        #region Constructor
        public UpdateHandler(IBotService botService, IOptionsMonitor<SettingsModel> settingsMonitor, Core core, CacheService cache)
        {
            _botService = botService;
            _settingsMonitor = settingsMonitor;
            _core = core;
            _cache = cache;
        }
        #endregion

        #region Handle Methods

        [Obsolete]
        public async Task HandleUpdateAsync(ITelegramBotClient botClient, Update update, CancellationToken cancellationToken)
        {
            if (_settings == null)
            {
                _logger.Error($"{GetThis()}: Settings not found!");
                return;
            }
            Message? message = null;
            CallbackQuery? callbackQuery = null;
            string chatId = string.Empty;
            UserDataModel currentUser;
            string? text = "";

            if (update.Type == UpdateType.Message && update.Message?.Text != null)
            {
                message = update.Message;
                chatId = message.Chat.Id.ToString();
                text = message.Text;
            }
            else if (update.Type == UpdateType.CallbackQuery && update.CallbackQuery?.Data != null)
            {
                callbackQuery = update.CallbackQuery;
                text = callbackQuery.Data;
                if (callbackQuery != null && callbackQuery.Message != null)
                {
                    chatId = callbackQuery.Message.Chat.Id.ToString();
                }
            }

            if (chatId != string.Empty)
            {
                currentUser = GetCurrentUser(chatId.ToString());

                if (text.Contains("login") || text.Contains("start"))
                {
                    currentUser.Status = Enums.Status.WaitingForLogin;
                    currentUser.Token = null;
                    currentUser.Message = null;
                    currentUser.PhoneNumber = null;
                    UpdateCurrentUser(currentUser);
                }

                switch (currentUser.Status)
                {
                    case Enums.Status.WaitingForLogin:
                        await ShowPhoneMenuAsync(currentUser, cancellationToken);
                        break;

                    case Enums.Status.WaitingForNumber:
                        if (callbackQuery != null)
                        {
                            currentUser.Message = callbackQuery.Data;
                            await SendLoginAsync(currentUser, cancellationToken);
                        }
                        break;

                    case Enums.Status.WaitingForOtp:
                        currentUser.Message = text;
                        await SendOtpAsync(currentUser, cancellationToken);
                        break;

                    case Enums.Status.WaitingForCommand:
                        currentUser.Message = text;
                        if (currentUser.Command.IsNullOrEmpty())
                        {
                            currentUser.Command = text;
                            UpdateCurrentUser(currentUser);
                        }
                        await RunCommandAsync(currentUser, cancellationToken);
                        break;

                    default:
                        //if (message != null)
                        //{
                        //    await HandleMessageAsync(message, cancellationToken);
                        //}
                        //else if (callbackQuery != null)
                        //{
                        //    await HandleCallbackQueryAsync(callbackQuery, cancellationToken);
                        //}
                        await _botService.Client.SendTextMessageAsync(
                                chatId: chatId,
                                text: "Unknown command!",
                                cancellationToken: cancellationToken
                                );
                        break;
                }
            }
        }

        [Obsolete]
        private async Task HandleMessageAsync(Message message, CancellationToken cancellationToken)
        {
            //var userName = message.From?.Username ?? message.From?.FirstName;
            //await ShowBrandMenu(chatId, cancellationToken);

            if (string.IsNullOrEmpty(message.Text))
            {
                return;
            }

            var chatId = message.Chat.Id;
            var text = message.Text?.ToLower();

            switch (text)
            {
                case "/menu":
                case "/start":
                    WaitingForNumber[chatId] = false;
                    WaitingForOtp[chatId] = false;
                    WaitingForLink[chatId] = false;
                    await ShowMainMenu(chatId, cancellationToken);
                    break;

                case "/disableall":
                    WaitingForLink[chatId] = false;
                    WaitingForOtp[chatId] = false;
                    WaitingForNumber[chatId] = true; // Set user state to expect a number
                    //await _botService.Client.SendTextMessageAsync(
                    //    chatId: chatId,
                    //    text: "Please enter your phone number (exp. 09123456789):",
                    //    cancellationToken: cancellationToken
                    //);
                    //await ShowPhoneMenu(chatId, cancellationToken);
                    break;

                case "/insertproduct":
                    WaitingForLink[chatId] = true;
                    WaitingForOtp[chatId] = false;
                    WaitingForNumber[chatId] = false;
                    await _botService.Client.SendTextMessageAsync(
                        chatId: chatId,
                        text: "Please enter the SnappShop link:",
                        cancellationToken: cancellationToken
                    );
                    break;

                default:
                    if (WaitingForNumber.TryGetValue(chatId, out bool waiting) && waiting)
                    {
                        if (new Regex("^09\\d{9}$").IsMatch(text.Trim()))
                        {
                            WaitingForNumber[chatId] = false;
                            // Send OTP
                            PhoneNumber[chatId] = text.Trim();

                            var sendOtp = await _core.PreLoginAsync(text.Trim());
                            if (sendOtp.IsSuccess)
                            {
                                WaitingForOtp[chatId] = true;
                                await _botService.Client.SendTextMessageAsync(
                                    chatId: chatId,
                                    text: "Please enter SnapShop OTP:",
                                    cancellationToken: cancellationToken
                                );
                            }
                            else
                            {
                                WaitingForOtp[chatId] = false;
                                string msg = "Error: ";
                                foreach (var err in sendOtp.Errors)
                                {
                                    msg += ", " + err;
                                }
                                await _botService.Client.SendTextMessageAsync(
                                    chatId: chatId,
                                    text: msg,
                                    cancellationToken: cancellationToken
                                );
                            }
                        }
                        else
                        {
                            await _botService.Client.SendTextMessageAsync(
                               chatId: chatId,
                               text: "Phone Number is incorrect!",
                               cancellationToken: cancellationToken
                               );
                        }
                    }
                    else if (WaitingForOtp.TryGetValue(chatId, out bool waitingOtp) && waitingOtp)
                    {
                        if (PhoneNumber.TryGetValue(chatId, out var pNumber) && pNumber != null)
                        {
                            if (int.TryParse(text.Trim(), out int number))
                            {
                                WaitingForOtp[chatId] = false;

                                var data = await _core.OtpLoginAsync(pNumber, text.Trim());
                                if (data.IsSuccess)
                                {
                                    await _botService.Client.SendTextMessageAsync(
                                        chatId: chatId,
                                        text: "Please wait for the task to be completed.",
                                        cancellationToken: cancellationToken
                                        );
                                    //data.Value.Token

                                    await Task.Delay(1000);

                                    var token = data.Value.Token;
                                    //token = _settings.SnappShopToken;

                                    var result = await _core.DisableAllAsync(token, _settings.ShopCode);
                                    if (result.IsSuccess)
                                    {
                                        UserToken[message.From?.Username!] = token;
                                        await _botService.Client.SendTextMessageAsync(
                                            chatId: chatId,
                                            text: $"The task is completed. ({result.Value} Disabled)",
                                            cancellationToken: cancellationToken
                                            );
                                    }
                                    else
                                    {
                                        string msg = GetAllResultErrorMessages(result.Errors);
                                        await _botService.Client.SendTextMessageAsync(
                                        chatId: chatId,
                                        text: msg,
                                        cancellationToken: cancellationToken
                                        );
                                    }
                                }
                                else
                                {
                                    WaitingForOtp[chatId] = false;
                                    string msg = GetAllResultErrorMessages(data.Errors);
                                    await _botService.Client.SendTextMessageAsync(
                                        chatId: chatId,
                                        text: msg,
                                        cancellationToken: cancellationToken
                                    );
                                }

                            }
                            else if (WaitingForLink.TryGetValue(chatId, out bool waitingLink) && waitingLink)
                            {
                                UserToken.TryGetValue(message.From?.Username!, out string? token);
                                if (token != null)
                                {
                                    var data = await _core.InsertProductAsync(text.Trim(), token);
                                }
                                else
                                {
                                    WaitingForOtp[chatId] = true;
                                    await _botService.Client.SendTextMessageAsync(
                                        chatId: chatId,
                                        text: "Please enter SnapShop OTP:",
                                        cancellationToken: cancellationToken
                                    );
                                }
                            }
                            else
                            {
                                await _botService.Client.SendTextMessageAsync(
                                    chatId: chatId,
                                    text: "Please enter only numbers!",
                                    cancellationToken: cancellationToken
                                    );
                            }
                        }
                    }
                    else
                    {
                        await _botService.Client.SendTextMessageAsync(
                                chatId: chatId,
                                text: "Unknown command! Use /menu for options.",
                                cancellationToken: cancellationToken
                                );
                        WaitingForNumber[chatId] = false;
                        WaitingForOtp[chatId] = false;
                        WaitingForLink[chatId] = false;
                    }
                    break;
            }
        }

        [Obsolete]
        private async Task HandleCallbackQueryAsync(CallbackQuery callbackQuery, CancellationToken cancellationToken)
        {
            var chatId = callbackQuery.Message.Chat.Id;

            switch (callbackQuery.Data)
            {
                case "disableall":
                    WaitingForLink[chatId] = false;
                    WaitingForOtp[chatId] = false;
                    WaitingForNumber[chatId] = true; // Set user state to expect a number
                    //await _botService.Client.SendTextMessageAsync(
                    //    chatId: chatId,
                    //    text: "Please enter your phone number (exp. 09123456789):",
                    //    cancellationToken: cancellationToken
                    //);
                    //await ShowPhoneMenu(chatId, cancellationToken);
                    break;

                case "insertproduct":
                    WaitingForLink[chatId] = true;
                    WaitingForOtp[chatId] = false;
                    WaitingForNumber[chatId] = false;
                    await _botService.Client.SendTextMessageAsync(
                        chatId: chatId,
                        text: "Please enter the SnappShop link:",
                        cancellationToken: cancellationToken
                    );
                    break;

                case "return_to_main_menu":
                    WaitingForLink[chatId] = false;
                    WaitingForNumber[chatId] = false;
                    WaitingForOtp[chatId] = false;
                    await ShowMainMenu(chatId, cancellationToken);
                    break;

                default:
                    if (WaitingForNumber.TryGetValue(chatId, out bool waiting) && waiting)
                    {
                        if (_settings.Users != null && _settings.Users.Count > 0)
                        {
                            var user = _settings.Users.FirstOrDefault(c => c.Phone == callbackQuery.Data);
                            if (user != null)
                            {
                                WaitingForNumber[chatId] = false;
                                // Send OTP
                                PhoneNumber[chatId] = user.Phone;

                                var sendOtp = await _core.PreLoginAsync(user.Phone);
                                if (sendOtp.IsSuccess)
                                {
                                    WaitingForOtp[chatId] = true;
                                    await _botService.Client.SendTextMessageAsync(
                                        chatId: chatId,
                                        text: "Please enter SnapShop OTP:",
                                        cancellationToken: cancellationToken
                                    );
                                }
                                else
                                {
                                    WaitingForOtp[chatId] = false;
                                    string msg = "Error: ";
                                    foreach (var err in sendOtp.Errors)
                                    {
                                        msg += ", " + err;
                                    }
                                    await _botService.Client.SendTextMessageAsync(
                                        chatId: chatId,
                                        text: msg,
                                        cancellationToken: cancellationToken
                                    );
                                }
                            }
                        }
                    }

                    break;
            }

            await _botService.Client.AnswerCallbackQueryAsync(callbackQuery.Id, cancellationToken: cancellationToken);
        }

        public Task HandleErrorAsync(ITelegramBotClient botClient, Exception exception, CancellationToken cancellationToken)
        {
            var errorMessage = exception switch
            {
                ApiRequestException apiEx => $"Telegram API Error:\n[{apiEx.ErrorCode}] {apiEx.Message}",
                _ => exception.ToString()
            };

            _logger.Error($"{GetThis()}: {errorMessage}");

            Console.WriteLine(errorMessage);
            return Task.CompletedTask;
        }

        #endregion

        #region Main Methods
        [Obsolete]
        private async Task RunCommandAsync(UserDataModel currentUser, CancellationToken cancellationToken)
        {
            if (currentUser.Command != null)
            {
                bool isResetCommand = false;
                if (currentUser.Command.Contains("main_menu"))
                {
                    await ShowMainMenuAsync(currentUser, cancellationToken);
                    isResetCommand = true;
                }
                else if (currentUser.Command.Contains("ask_logout"))
                {
                    await LogoutAsyne(currentUser, cancellationToken);
                    isResetCommand = true;
                }
                else if (currentUser.Command.Contains("ask_last_crawler_data"))
                {
                    await GetlastCrawlerDataAsync(currentUser, cancellationToken);
                    isResetCommand = true;
                }
                else if (currentUser.Command.Contains("ask_product_data"))
                {
                    await _botService.Client.SendTextMessageAsync(
                        chatId: currentUser.ChatId,
                        text: "Enter the Product Code (SKU):",
                        cancellationToken: cancellationToken
                     );
                    currentUser.Command = "ask_product_code_number";
                    currentUser.Message = null;
                }
                else if (currentUser.Command.Contains("ask_product_code_number"))
                {
                    await GetProductInformationAsync(currentUser, cancellationToken);
                    isResetCommand = true;
                }
                else if (currentUser.Command.Contains("ask_product_stock_zero"))
                {
                    await ChangeAllProductStockAsync(currentUser, cancellationToken);
                    isResetCommand = true;
                }
                else if (currentUser.Command.Contains("ask_disable_all_product"))
                {
                    await DisableAllAsync(currentUser, cancellationToken);
                    isResetCommand = true;
                }
                else if (currentUser.Command.Contains("ask_crawler_switch_off"))
                {
                    await ChangeCrawlerSwitchAsync(false, currentUser, cancellationToken);
                    isResetCommand = true;
                }
                else if (currentUser.Command.Contains("ask_crawler_switch_on"))
                {
                    await ChangeCrawlerSwitchAsync(true, currentUser, cancellationToken);
                    isResetCommand = true;
                }
                else
                {
                    await _botService.Client.SendTextMessageAsync(
                            chatId: currentUser.ChatId,
                            text: "Unknown command!",
                            cancellationToken: cancellationToken
                            );
                    isResetCommand = true;
                }

                currentUser.Status = Enums.Status.WaitingForCommand;
                if (isResetCommand)
                {
                    currentUser.Command = null;
                    currentUser.Message = null;
                }
                UpdateCurrentUser(currentUser);
            }
        }

        private void UpdateCurrentUser(UserDataModel currentUser)
        {
            _cache.Set<UserDataModel>(currentUser.ChatId,
                                          currentUser,
                                          DateTimeOffset.UtcNow.AddHours(8));
        }

        private UserDataModel GetCurrentUser(string chatId)
        {
            UserDataModel userDataModel = new();
            UserDataModel? user = _cache.Get<UserDataModel>(chatId.ToString());
            if (user == null)
            {
                userDataModel = new UserDataModel
                {
                    ChatId = chatId,
                    Message = null,
                    PhoneNumber = null,
                    Token = null,
                    Status = Enums.Status.WaitingForLogin,
                };
                UpdateCurrentUser(userDataModel);
            }
            else
            {
                userDataModel = user;
            }
            return userDataModel;
        }
        #endregion

        #region Methods
        [Obsolete]
        private async Task ShowMainMenu(long chatId, CancellationToken cancellationToken)
        {
            var inlineKeyboard = new InlineKeyboardMarkup(new[]
            {
                new[] { InlineKeyboardButton.WithCallbackData("Disable All Product", "disableall") },
                //new[] { InlineKeyboardButton.WithCallbackData("Insert a Product", "insertproduct") }
            });

            await _botService.Client.SendTextMessageAsync(chatId, "Main Menu:", replyMarkup: inlineKeyboard, cancellationToken: cancellationToken);
        }

        [Obsolete]
        private async Task ShowPhoneMenuAsync(UserDataModel currentUser, CancellationToken cancellationToken)
        {
            var chatId = currentUser.ChatId;
            if (_settings == null || _settings.Users == null || _settings.Users!.Count <= 0)
            {
                await _botService.Client.SendTextMessageAsync(
                chatId: chatId,
                text: "Error in loading the setting.",
                cancellationToken: cancellationToken
                );
                return;
            }
            InlineKeyboardMarkup inlineKeyboard = new InlineKeyboardMarkup();
            foreach (var user in _settings.Users!)
            {
                //inlineKeyboard.AddNewRow([InlineKeyboardButton.WithCallbackData(user.Name, user.Phone), InlineKeyboardButton.WithCallbackData(user.Name, user.Phone)]);
                inlineKeyboard.AddNewRow([InlineKeyboardButton.WithCallbackData(user.Name, user.Phone)]);
            }

            //inlineKeyboard.AddNewRow([InlineKeyboardButton.WithCallbackData("Return to Main Menu", "return_to_main_menu")]);
            await _botService.Client.SendTextMessageAsync(
                chatId: chatId,
                text: "Select a user to login:",
                replyMarkup: inlineKeyboard,
                cancellationToken: cancellationToken
                );
            currentUser.Status = Enums.Status.WaitingForNumber;
            UpdateCurrentUser(currentUser);
        }

        [Obsolete]
        private async Task SendLoginAsync(UserDataModel currentUser, CancellationToken cancellationToken)
        {
            var chatId = currentUser.ChatId;
            try
            {
                if (_settings.Users != null && _settings.Users.Count > 0)
                {
                    var selectedUser = _settings.Users.FirstOrDefault(c => c.Phone == currentUser.Message);
                    if (selectedUser != null)
                    {
                        var sendOtp = await _core.PreLoginAsync(selectedUser.Phone);
                        if (sendOtp.IsSuccess)
                        //GiliX.Common.Result sendOtp = new();
                        //if (true)
                        {
                            await _botService.Client.SendTextMessageAsync(
                                chatId: chatId,
                                text: "Please enter SnapShop OTP:",
                                cancellationToken: cancellationToken
                            );
                            currentUser.Status = Enums.Status.WaitingForOtp;
                            currentUser.PhoneNumber = selectedUser.Phone;
                            UpdateCurrentUser(currentUser);
                        }
                        else
                        {
                            string msg = "Error: ";
                            foreach (var err in sendOtp.Errors)
                            {
                                msg += ", " + err;
                            }
                            await _botService.Client.SendTextMessageAsync(
                                chatId: chatId,
                                text: msg,
                                cancellationToken: cancellationToken
                            );
                        }
                    }
                    else
                    {
                        await _botService.Client.SendTextMessageAsync(
                                chatId: chatId,
                                text: "the Selected User not found!",
                                cancellationToken: cancellationToken
                            );
                    }
                }
            }
            catch (Exception ex)
            {
                var msg = GetAllErrorMessages(ex);
                _logger.Error($"{GetThis()}: {msg}");
                await _botService.Client.SendTextMessageAsync(
                                chatId: chatId,
                                text: msg,
                                cancellationToken: cancellationToken
                            );
            }
        }

        [Obsolete]
        private async Task SendOtpAsync(UserDataModel currentUser, CancellationToken cancellationToken)
        {
            var chatId = currentUser.ChatId;
            try
            {
                var data = await _core.OtpLoginAsync(currentUser.PhoneNumber!, currentUser.Message!);
                if (data.IsSuccess)
                //GiliX.Common.Result data = new();
                //if (true)
                {
                    var token = "token";
                    token = data.Value.Token;
                    currentUser.Token = token;
                    currentUser.Message = null;
                    currentUser.Status = Enums.Status.WaitingForCommand;
                    UpdateCurrentUser(currentUser);

                    // Show Main Menu
                    await ShowMainMenuAsync(currentUser, cancellationToken);
                }
                else
                {
                    string msg = GetAllResultErrorMessages(data.Errors);
                    await _botService.Client.SendTextMessageAsync(
                        chatId: chatId,
                        text: msg,
                        cancellationToken: cancellationToken
                    );
                    _logger.Error($"{GetThis()}: {msg}");
                }
            }
            catch (Exception ex)
            {
                var msg = GetAllErrorMessages(ex);
                _logger.Error($"{GetThis()}: {msg}");
                await _botService.Client.SendTextMessageAsync(
                                chatId: chatId,
                                text: msg,
                                cancellationToken: cancellationToken
                            );
            }
        }

        [Obsolete]
        private async Task ShowMainMenuAsync(UserDataModel currentUser, CancellationToken cancellationToken)
        {
            var chatId = currentUser.ChatId;
            try
            {
                bool showDisableAll = false;
                if (currentUser.PhoneNumber != null)
                {
                    // Update Menu

                    var commands = new List<BotCommand>
                    {
                        new BotCommand { Command = "main_menu", Description = "Main Menu" }
                        //new BotCommand { Command = "last_crawler_data", Description = "Show Last Crawler Data" },
                        //new BotCommand { Command = "product_data", Description = "Show Product Data" },
                        //new BotCommand { Command = "product_stock_zero", Description = "Set All Product Stocks To Zero" },
                        //new BotCommand { Command = "insert_product", Description = "Insert a SnapShop Product" }
                    };
                    //if (showDisableAll)
                    //{
                    //    commands.Add(new BotCommand { Command = "disable_all_product", Description = "Disable All Product" });
                    //}
                    commands.Add(new BotCommand { Command = "ask_logout", Description = "Logout!" });
                    await _botService.Client.SetMyCommandsAsync(commands, scope: new BotCommandScopeChat() { ChatId = chatId });

                    //

                    string phoneNumber = currentUser.PhoneNumber;
                    var words = new List<string> {
                        "09123353287",
                        "09059221870",
                    };
                    if (words.Any(w => phoneNumber.Contains(w)))
                    {
                        showDisableAll = true;
                    }
                    var inlineKeyboard = new InlineKeyboardMarkup();
                    var crawlerServiceStatus = await _core.GetCrawlerServiceStatusAsync();
                    if (crawlerServiceStatus == "ON")
                    {
                        inlineKeyboard.AddNewRow(InlineKeyboardButton.WithCallbackData($"Crawler Service Is ON (Click To Switch OFF)", "ask_crawler_switch_off"));
                    }
                    else if (crawlerServiceStatus == "OFF")
                    {
                        inlineKeyboard.AddNewRow(InlineKeyboardButton.WithCallbackData($"Crawler Service Is OFF (Click To Switch ON)", "ask_crawler_switch_on"));
                    }
                    inlineKeyboard.AddNewRow(InlineKeyboardButton.WithCallbackData("Show Last Crawler Data", "ask_last_crawler_data"));
                    inlineKeyboard.AddNewRow(InlineKeyboardButton.WithCallbackData("Show Product Data", "ask_product_data"));
                    inlineKeyboard.AddNewRow(InlineKeyboardButton.WithCallbackData("Set All Product Stocks To Zero", "ask_product_stock_zero"));
                    //inlineKeyboard.AddNewRow(InlineKeyboardButton.WithCallbackData("Insert a SnapShop Product", "ask_insert_product"));
                    if (showDisableAll)
                    {
                        inlineKeyboard.AddNewRow(InlineKeyboardButton.WithCallbackData("Disable All Product", "ask_disable_all_product"));
                    }
                    inlineKeyboard.AddNewRow(InlineKeyboardButton.WithCallbackData("Logout!", "ask_logout"));

                    await _botService.Client.SendTextMessageAsync(chatId, $"Main Menu (you are login with: {phoneNumber}):", replyMarkup: inlineKeyboard, cancellationToken: cancellationToken);
                }
            }
            catch (Exception ex)
            {
                var msg = GetAllErrorMessages(ex);
                _logger.Error($"{GetThis()}: {msg}");
                await _botService.Client.SendTextMessageAsync(
                                chatId: chatId,
                                text: msg,
                                cancellationToken: cancellationToken
                            );
            }

        }

        [Obsolete]
        private async Task LogoutAsyne(UserDataModel currentUser, CancellationToken cancellationToken)
        {
            var chatId = currentUser.ChatId;

            currentUser.Status = Enums.Status.WaitingForLogin;
            currentUser.Message = null;
            currentUser.Token = null;
            currentUser.PhoneNumber = null;
            UpdateCurrentUser(currentUser);

            var commands = new List<BotCommand>
            {
                new BotCommand { Command = "login", Description = "Login" }
            };
            await _botService.Client.SetMyCommandsAsync(commands, scope: new BotCommandScopeChat() { ChatId = chatId });

            await _botService.Client.SendTextMessageAsync(
                                        chatId: chatId,
                                        text: "You are logged out!",
                                        cancellationToken: cancellationToken
                                    );
        }

        [Obsolete]
        private async Task GetlastCrawlerDataAsync(UserDataModel currentUser, CancellationToken cancellationToken)
        {
            var chatId = currentUser.ChatId;
            await _botService.Client.SendTextMessageAsync(
                                        chatId: chatId,
                                        text: "Please wait for the loading data...",
                                        cancellationToken: cancellationToken
                                    );
            var data = await _core.GetlastCrawlerDataAsync();
            if (data.IsSuccess)
            {
                await _botService.Client.SendTextMessageAsync(
                                        chatId: chatId,
                                        text: data.Value,
                                        cancellationToken: cancellationToken
                                    );
            }
            else
            {
                string msg = GetAllResultErrorMessages(data.Errors);
                await _botService.Client.SendTextMessageAsync(
                    chatId: chatId,
                    text: msg,
                    cancellationToken: cancellationToken
                );
            }
        }

        [Obsolete]
        private async Task GetProductInformationAsync(UserDataModel currentUser, CancellationToken cancellationToken)
        {
            var chatId = currentUser.ChatId;
            if (currentUser.Message != null)
            {
                await _botService.Client.SendTextMessageAsync(
                                       chatId: chatId,
                                       text: "Please wait for the finding the data...",
                                       cancellationToken: cancellationToken
                                   );
                var data = await _core.GetProductInformationAsync(currentUser.Message.Trim());
                if (data.IsSuccess)
                {
                    await _botService.Client.SendTextMessageAsync(
                                            chatId: chatId,
                                            text: data.Value,
                                            cancellationToken: cancellationToken
                                        );
                }
                else
                {
                    string msg = GetAllResultErrorMessages(data.Errors);
                    await _botService.Client.SendTextMessageAsync(
                        chatId: chatId,
                        text: msg,
                        cancellationToken: cancellationToken
                    );
                }
            }
            else
            {
                await _botService.Client.SendTextMessageAsync(
                                           chatId: chatId,
                                           text: "the message is empty!",
                                           cancellationToken: cancellationToken
                                       );
            }
        }

        [Obsolete]
        private async Task ChangeAllProductStockAsync(UserDataModel currentUser, CancellationToken cancellationToken)
        {
            var chatId = currentUser.ChatId;
            await _botService.Client.SendTextMessageAsync(
                                       chatId: chatId,
                                       text: "Please wait for doing the task, This may take a long time....",
                                       cancellationToken: cancellationToken
                                   );
            var data = await _core.ChangeAllProductStockAsync();
            if (data.IsSuccess)
            {
                await _botService.Client.SendTextMessageAsync(
                                        chatId: chatId,
                                        text: data.Value,
                                        cancellationToken: cancellationToken
                                    );
            }
            else
            {
                string msg = GetAllResultErrorMessages(data.Errors);
                await _botService.Client.SendTextMessageAsync(
                    chatId: chatId,
                    text: msg,
                    cancellationToken: cancellationToken
                );
            }
        }

        [Obsolete]
        private async Task DisableAllAsync(UserDataModel currentUser, CancellationToken cancellationToken)
        {
            var chatId = currentUser.ChatId;
            if (currentUser.Token != null)
            {
                await _botService.Client.SendTextMessageAsync(
                        chatId: chatId,
                        text: "Please wait for the task to be completed, This may take a long time....",
                        cancellationToken: cancellationToken
                        );

                var result = await _core.DisableAllAsync(currentUser.Token, _settings.ShopCode);
                if (result.IsSuccess)
                {
                    await _botService.Client.SendTextMessageAsync(
                        chatId: chatId,
                        text: $"The task is completed. ({result.Value} Disabled)",
                        cancellationToken: cancellationToken
                        );
                }
                else
                {
                    string msg = GetAllResultErrorMessages(result.Errors);
                    await _botService.Client.SendTextMessageAsync(
                    chatId: chatId,
                    text: msg,
                    cancellationToken: cancellationToken
                    );
                }
            }
            else
            {
                await _botService.Client.SendTextMessageAsync(
                        chatId: chatId,
                        text: "The token is null or expired! Please Login again.",
                        cancellationToken: cancellationToken
                        );

                await LogoutAsyne(currentUser, cancellationToken);

                await ShowPhoneMenuAsync(currentUser, cancellationToken);
            }
        }

        [Obsolete]
        private async Task ChangeCrawlerSwitchAsync(bool status,UserDataModel currentUser, CancellationToken cancellationToken)
        {
            var chatId = currentUser.ChatId;

            var result = await _core.SetCrawlerServiceStatusAsync(status);
            await _botService.Client.SendTextMessageAsync(
                    chatId: currentUser.ChatId,
                    text: $"The crawler service is switched {result}.",
                    cancellationToken: cancellationToken
                    );

            await ShowMainMenuAsync(currentUser, cancellationToken);

        }
        #endregion
    }
}
