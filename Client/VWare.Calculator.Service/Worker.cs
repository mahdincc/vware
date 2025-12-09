using Application.Persistence;
using Domains.Enums;
using Domains.Models.Calculator;
using Microsoft.Extensions.Options;
using Serilog;
using SnappShopAdmin.Base;
using VWare.Calculator.Service.Infrastructure;

namespace VWare.Calculator.Service
{
    public class Worker : BackgroundService
    {
        #region Fields and Variables
        private static readonly Serilog.ILogger _logger = Log.ForContext<Worker>();
        private SettingsModel? _settingsValue;
        private SettingsModel _settings
        {
            get => _settingsValue ??= _settingsMonitor.CurrentValue;
            set => _settingsValue = value;
        }
        private readonly IOptionsMonitor<SettingsModel> _settingsMonitor;
        private readonly Core _core;
        private readonly IServiceProvider _serviceProvider;
        private readonly GoogleSheet _googleSheet;
        #endregion

        #region Help Methods
        public SettingsModel FinalSetting(SettingsModel settings, ExcelSettingsModel excelSettings)
        {
            if (excelSettings.RepetitionPerDayInMinutes != null)
                settings.Calculator.RepetitionPerDayInMinutes = (int)excelSettings.RepetitionPerDayInMinutes;
            if (excelSettings.CrawlAndStoreRepetitionInMinutes != null)
                settings.Calculator.CrawlAndStoreRepetitionInMinutes = (int)excelSettings.CrawlAndStoreRepetitionInMinutes;
            if (excelSettings.SnappShopUpdateRepetitionInMinutes != null)
                settings.Calculator.SnappShopUpdateRepetitionInMinutes = (int)excelSettings.SnappShopUpdateRepetitionInMinutes;

            if (excelSettings.MinimumProfitPercentage != null)
                settings.Calculator.MinimumProfitPercentage = (decimal)excelSettings.MinimumProfitPercentage;

            if (excelSettings.MaximumProfitPercentage != null)
                settings.Calculator.MaximumProfitPercentage = (decimal)excelSettings.MaximumProfitPercentage;

            if (excelSettings.DiscountPercentage != null)
                settings.Calculator.DiscountPercentage = (decimal)excelSettings.DiscountPercentage;

            if (excelSettings.Commission != null)
                settings.Calculator.SnappShop.Commission = (decimal)excelSettings.Commission;

            if (excelSettings.DeliveryCost != null)
                settings.Calculator.SnappShop.DeliveryCost = (long)excelSettings.DeliveryCost;

            if (excelSettings.PriceBalanceUnit != null)
                settings.Calculator.SnappShop.PriceBalanceUnit = (long)excelSettings.PriceBalanceUnit;

            if (excelSettings.UseFixPrice != null)
                settings.Calculator.SnappShop.UseFixPrice = (bool)excelSettings.UseFixPrice;

            if (excelSettings.Active != null)
                settings.Active = (bool)excelSettings.Active;

            if (excelSettings.OnlyBoxMode != null)
                settings.Calculator.SnappShop.OnlyBoxMode = (bool)excelSettings.OnlyBoxMode;

            if (excelSettings.Stock != null)
                settings.Calculator.SnappShop.Stock = (int)excelSettings.Stock;

            if (excelSettings.Type != null)
                settings.Calculator.Type = (CalculatorType)excelSettings.Type;

            return settings;
        }

        public ExcelSettingsModel GetExcelSettings(List<List<object>>? dataList)
        {
            ExcelSettingsModel model = new();
            try
            {
                if (dataList != null)
                {
                    var repetitionPerDayInMinutes = dataList.FirstOrDefault(q => q[0].Equals("RepetitionPerDayInMinutes"));
                    if (repetitionPerDayInMinutes != null && repetitionPerDayInMinutes[1] != null)
                    {
                        model.RepetitionPerDayInMinutes = int.Parse(repetitionPerDayInMinutes[1].ToString()!);
                    }
                    var crawlAndStoreRepetition = dataList.FirstOrDefault(q => q[0].Equals("CrawlAndStoreRepetitionInMinutes"));
                    if (crawlAndStoreRepetition != null && crawlAndStoreRepetition[1] != null)
                    {
                        model.CrawlAndStoreRepetitionInMinutes = int.Parse(crawlAndStoreRepetition[1].ToString()!);
                    }
                    var snappShopUpdateRepetition = dataList.FirstOrDefault(q => q[0].Equals("SnappShopUpdateRepetitionInMinutes"));
                    if (snappShopUpdateRepetition != null && snappShopUpdateRepetition[1] != null)
                    {
                        model.SnappShopUpdateRepetitionInMinutes = int.Parse(snappShopUpdateRepetition[1].ToString()!);
                    }
                    //
                    var minimumProfitPercentage = dataList.FirstOrDefault(q => q[0].Equals("MinimumProfitPercentage"));
                    if (minimumProfitPercentage != null && minimumProfitPercentage[1] != null)
                    {
                        model.MinimumProfitPercentage = decimal.Parse(minimumProfitPercentage[1].ToString()!);
                    }
                    //
                    var maximumProfitPercentage = dataList.FirstOrDefault(q => q[0].Equals("MaximumProfitPercentage"));
                    if (maximumProfitPercentage != null && maximumProfitPercentage[1] != null)
                    {
                        model.MaximumProfitPercentage = decimal.Parse(maximumProfitPercentage[1].ToString()!);
                    }
                    //
                    var discountPercentage = dataList.FirstOrDefault(q => q[0].Equals("DiscountPercentage"));
                    if (discountPercentage != null && discountPercentage[1] != null)
                    {
                        model.DiscountPercentage = decimal.Parse(discountPercentage[1].ToString()!);
                    }
                    //
                    var commission = dataList.FirstOrDefault(q => q[0].Equals("Commission"));
                    if (commission != null && commission[1] != null)
                    {
                        model.Commission = decimal.Parse(commission[1].ToString()!);
                    }
                    //
                    var deliveryCost = dataList.FirstOrDefault(q => q[0].Equals("DeliveryCost"));
                    if (deliveryCost != null && deliveryCost[1] != null)
                    {
                        model.DeliveryCost = long.Parse(deliveryCost[1].ToString()!);
                    }
                    //
                    var priceBalanceUnit = dataList.FirstOrDefault(q => q[0].Equals("PriceBalanceUnit"));
                    if (priceBalanceUnit != null && priceBalanceUnit[1] != null)
                    {
                        model.PriceBalanceUnit = long.Parse(priceBalanceUnit[1].ToString()!);
                    }
                    //
                    var useFixPrice = dataList.FirstOrDefault(q => q[0].Equals("UseFixPrice"));
                    if (useFixPrice != null && useFixPrice[1] != null)
                    {
                        model.UseFixPrice = bool.Parse(useFixPrice[1].ToString()!);
                    }
                    //
                    var active = dataList.FirstOrDefault(q => q[0].Equals("Active"));
                    if (active != null && active[1] != null)
                    {
                        model.Active = bool.Parse(active[1].ToString()!);
                    }
                    //
                    var onlyBoxMode = dataList.FirstOrDefault(q => q[0].Equals("OnlyBoxMode"));
                    if (onlyBoxMode != null && onlyBoxMode[1] != null)
                    {
                        model.OnlyBoxMode = bool.Parse(onlyBoxMode[1].ToString()!);
                    }
                    //
                    var stock = dataList.FirstOrDefault(q => q[0].Equals("Stock"));
                    if (stock != null && stock[1] != null)
                    {
                        model.Stock = int.Parse(stock[1].ToString()!);
                    }
                    //
                    var type = dataList.FirstOrDefault(q => q[0].Equals("CalculatorType"));
                    if (type != null && type[1] != null)
                    {
                        model.Type = (CalculatorType)Enum.Parse(typeof(CalculatorType), type[1].ToString()!, true);
                    }
                }
            }
            catch (Exception ex)
            {
                var msg = ex.Message;
                if (ex.InnerException != null && !string.IsNullOrEmpty(ex.InnerException.Message))
                {
                    msg += $", Inner: {ex.InnerException.Message}";
                }
                Serilog.Log.Error($"{GetThis()}: {msg}");
            }
            return model;
        }

        public string GetThis([System.Runtime.CompilerServices.CallerMemberName] string memberName = "")
        {
            return this.GetType().FullName + "." + memberName + "()";
        }
        #endregion

        #region Constructor
        public Worker(IServiceProvider serviceProvider, IOptionsMonitor<SettingsModel> settingsMonitor, Core core, GoogleSheet googleSheet)
        {
            _serviceProvider = serviceProvider;
            _settingsMonitor = settingsMonitor;
            _core = core;
            _googleSheet = googleSheet;
        }
        #endregion

        protected override async Task ExecuteAsync(CancellationToken stoppingToken)
        {
            if (_settings == null)
            {
                _logger.Error($"{GetThis()}: Settings not found!");
                return;
            }

            var nextCrawl = DateTime.UtcNow;
            var nextSnappUpdate = DateTime.UtcNow;

            while (!stoppingToken.IsCancellationRequested)
            {
                try
                {
                    await ApplyExcelSettingsAsync();

                    if (_settings.Active)
                    {
                        var crawlInterval = ResolveInterval(
                            _settings.Calculator.CrawlAndStoreRepetitionInMinutes,
                            _settings.Calculator.RepetitionPerDayInMinutes);
                        var snappInterval = ResolveInterval(
                            _settings.Calculator.SnappShopUpdateRepetitionInMinutes,
                            _settings.Calculator.RepetitionPerDayInMinutes);

                        var now = DateTime.UtcNow;
                        if (now >= nextCrawl)
                        {
                            await ExecuteServiceCycleAsync("CrawlingAndPriceStorage", () => _core.RunCrawlAndStoreAsync());
                            nextCrawl = DateTime.UtcNow + crawlInterval;
                        }

                        now = DateTime.UtcNow;
                        if (now >= nextSnappUpdate)
                        {
                            await ExecuteServiceCycleAsync("SnappShopPricingUpdate", () => _core.RunSnappShopUpdateAsync());
                            nextSnappUpdate = DateTime.UtcNow + snappInterval;
                        }
                    }
                    else
                    {
                        _logger.Warning("{Method}: Worker settings mark service as inactive. Waiting before rechecking.", GetThis());
                    }
                }
                catch (TaskCanceledException)
                {
                    _logger.Error("{Method}: Worker service is stopping.", GetThis());
                    break;
                }
                catch (Exception ex)
                {
                    var msg = ex.Message;
                    if (ex.InnerException != null && !string.IsNullOrEmpty(ex.InnerException.Message))
                    {
                        msg += $", Inner: {ex.InnerException.Message}";
                    }
                    _logger.Error("{Method}: {Message}", GetThis(), msg);
                }

                try
                {
                    await Task.Delay(TimeSpan.FromSeconds(10), stoppingToken);
                }
                catch (TaskCanceledException)
                {
                    _logger.Error("{Method}: Worker service is stopping.", GetThis());
                    break;
                }
            }
        }

        private async Task ApplyExcelSettingsAsync()
        {
            if (!_settings.UseGoogleSheetSettings)
            {
                return;
            }

            var excelList = await _googleSheet.GetGoogleSheetDataAsync(
                "Settings",
                "",
                _settings.Calculator.SnappShop.SpreadId);

            if (excelList != null)
            {
                _settings = FinalSetting(_settings, GetExcelSettings(excelList));
            }
        }

        private static TimeSpan ResolveInterval(int configuredMinutes, int fallbackMinutes)
        {
            var effectiveMinutes = configuredMinutes > 0
                ? configuredMinutes
                : fallbackMinutes;

            if (effectiveMinutes <= 0)
            {
                effectiveMinutes = 1;
            }

            return TimeSpan.FromMinutes(effectiveMinutes);
        }

        private async Task ExecuteServiceCycleAsync(string serviceName, Func<Task> work)
        {
            var start = DateTime.UtcNow;
            try
            {
                _logger.Information("{Service}: Starting run.", serviceName);
                await work();
                var duration = DateTime.UtcNow - start;
                _logger.Information("{Service}: Completed run (Duration: {Duration}).", serviceName, duration);
            }
            catch (Exception ex)
            {
                _logger.Error(ex, "{Service}: Run failed.", serviceName);
            }
        }
    }
}
