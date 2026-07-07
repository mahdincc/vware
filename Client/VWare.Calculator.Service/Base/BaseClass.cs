using Crawler.Core;
using Crawler.Provider;
using Crawler.Providers;
using Domains.Enums;
using Domains.Models.Calculator;
using Domains.Models.Crawler;
using GiliX.Common;
using System.Text.RegularExpressions;

namespace VWare.Calculator.Service.Base;

public abstract class BaseClass
{
    public string GetThis([System.Runtime.CompilerServices.CallerMemberName] string memberName = "")
    {
        return this.GetType().FullName + "." + memberName + "()";
    }

    public string GetAllErrorMessages(Exception ex)
    {
        var msg = ex.Message;
        if (ex.InnerException != null && !string.IsNullOrEmpty(ex.InnerException.Message))
        {
            msg += $", Inner: {ex.InnerException.Message}";
        }
        return msg;
    }

    public string GetAllResultErrorMessages(IReadOnlyList<string> errorLst)
    {
        string msg = "Error: ";
        foreach (var err in errorLst)
        {
            if (!err.Trim().IsNullOrEmpty())
            {
                msg += ", " + err;
            }
        }
        return msg;
    }

    public long RoundPrice(decimal price, long nearest)
    {
        //return (long)(Math.Round(price / nearest) * nearest);
        return (long)(Math.Floor(price / nearest) * nearest);
    }

    public string ReverseString(string text)
    {
        //return new string(text.ToCharArray().Reverse().ToArray());
        return "";
    }

    public string ReverseStringWithNumbers(string input)
    {
        // Use regex to find all numbers in the string
        var matches = Regex.Matches(input, @"\d+");
        string reversed = Regex.Replace(input, @"\d", ""); // Remove all numbers
        char[] reversedArray = reversed.ToCharArray();
        Array.Reverse(reversedArray);
        reversed = new string(reversedArray);

        // Insert the numbers back into their original positions
        foreach (Match match in matches)
        {
            reversed = reversed.Insert(match.Index, match.Value);
        }

        return reversed;
    }

    public Dictionary<Shop, ShopMapping> ShopMappings(SettingsModel settings)
    {
        var columnIndex = settings.GoogleSheet.ColumnIndex;
        var shop = settings.Calculator;

        return new Dictionary<Shop, ShopMapping>
        {
            { Shop.SnappShop, new ShopMapping { Shop = Shop.SnappShop, LinkColumn = columnIndex.SnappShopLink, ColorColumn = columnIndex.SnappShopColor, Creator = new ShopCreator<SnappShopProvider> { IsActive = shop.SnappShop.IsActive, Options = new CrawlerOptions { Delay = shop.SnappShop.TaskDelay, Method = shop.SnappShop.Method, RepeatCount = shop.SnappShop.NumberCrawlAttempts, ShowChrome = shop.SnappShop.ShowChrome, BatchSizeForRunTasks = shop.SnappShop.BatchSizeForRunTasks } } } },
            { Shop.Mobile140, new ShopMapping { Shop = Shop.Mobile140, LinkColumn = columnIndex.Mobile140Link, ColorColumn = columnIndex.Mobile140Color, Creator = new ShopCreator<Mobile140Provider> { IsActive = shop.Mobile140.IsActive, Options = new CrawlerOptions { Delay = shop.Mobile140.TaskDelay, Method = shop.Mobile140.Method, RepeatCount = shop.Mobile140.NumberCrawlAttempts, ShowChrome = shop.Mobile140.ShowChrome, BatchSizeForRunTasks = shop.Mobile140.BatchSizeForRunTasks } } } },
            { Shop.GooshiShop, new ShopMapping { Shop = Shop.GooshiShop, LinkColumn = columnIndex.GooshiShopLink, ColorColumn = columnIndex.GooshiShopColor, Creator = new ShopCreator<GooshiShopProvider> { IsActive = shop.GooshiShop.IsActive, Options = new CrawlerOptions { Delay = shop.GooshiShop.TaskDelay, Method = shop.GooshiShop.Method, RepeatCount = shop.GooshiShop.NumberCrawlAttempts, ShowChrome = shop.GooshiShop.ShowChrome, BatchSizeForRunTasks = shop.GooshiShop.BatchSizeForRunTasks } } } },
            { Shop.Lipak, new ShopMapping { Shop = Shop.Lipak, LinkColumn = columnIndex.LipakLink, ColorColumn = columnIndex.LipakColor, Creator = new ShopCreator<LipakProvider> { IsActive = shop.Lipak.IsActive, Options = new CrawlerOptions { Delay = shop.Lipak.TaskDelay, Method = shop.Lipak.Method, RepeatCount = shop.Lipak.NumberCrawlAttempts, ShowChrome = shop.Lipak.ShowChrome, BatchSizeForRunTasks = shop.Lipak.BatchSizeForRunTasks } } } },
            { Shop.TechnoLife, new ShopMapping { Shop = Shop.TechnoLife, LinkColumn = columnIndex.TechnoLifeLink, ColorColumn = columnIndex.TechnoLifeColor, Creator = new ShopCreator<TechnoLifeProvider> { IsActive = shop.TechnoLife.IsActive, Options = new CrawlerOptions { Delay = shop.TechnoLife.TaskDelay, Method = shop.TechnoLife.Method, RepeatCount = shop.TechnoLife.NumberCrawlAttempts, ShowChrome = shop.TechnoLife.ShowChrome, BatchSizeForRunTasks = shop.TechnoLife.BatchSizeForRunTasks } } } },
            { Shop.HamrahTel, new ShopMapping { Shop = Shop.HamrahTel, LinkColumn = columnIndex.HamrahTelLink, ColorColumn = columnIndex.HamrahTelColor, Creator = new ShopCreator<HamrahTelProvider> { IsActive = shop.HamrahTel.IsActive, Options = new CrawlerOptions { Delay = shop.HamrahTel.TaskDelay, Method = shop.HamrahTel.Method, RepeatCount = shop.HamrahTel.NumberCrawlAttempts, ShowChrome = shop.HamrahTel.ShowChrome, BatchSizeForRunTasks = shop.HamrahTel.BatchSizeForRunTasks } } } },
            { Shop.Farnaa, new ShopMapping { Shop = Shop.Farnaa, LinkColumn = columnIndex.FarnaaLink, ColorColumn = columnIndex.FarnaaColor, Creator = new ShopCreator<FarnaaProvider> { IsActive = shop.Farnaa.IsActive, Options = new CrawlerOptions { Delay = shop.Farnaa.TaskDelay, Method = shop.Farnaa.Method, RepeatCount = shop.Farnaa.NumberCrawlAttempts, ShowChrome = shop.Farnaa.ShowChrome, BatchSizeForRunTasks = shop.Farnaa.BatchSizeForRunTasks } } } },
            { Shop.Avaneed, new ShopMapping { Shop = Shop.Avaneed, LinkColumn = columnIndex.AvaneedLink, ColorColumn = columnIndex.AvaneedColor, Creator = new ShopCreator<AvaneedProvider> { IsActive = shop.Avaneed.IsActive, Options = new CrawlerOptions { Delay = shop.Avaneed.TaskDelay, Method = shop.Avaneed.Method, RepeatCount = shop.Avaneed.NumberCrawlAttempts, ShowChrome = shop.Avaneed.ShowChrome, BatchSizeForRunTasks = shop.Avaneed.BatchSizeForRunTasks } } } },
            { Shop.Barsam, new ShopMapping { Shop = Shop.Barsam, LinkColumn = columnIndex.BarsamLink, ColorColumn = columnIndex.BarsamColor, Creator = new ShopCreator<BarsamProvider> { IsActive = shop.Barsam.IsActive, Options = new CrawlerOptions { Delay = shop.Barsam.TaskDelay, Method = shop.Barsam.Method, RepeatCount = shop.Barsam.NumberCrawlAttempts, ShowChrome = shop.Barsam.ShowChrome, BatchSizeForRunTasks = shop.Barsam.BatchSizeForRunTasks } } } },
            { Shop.Ctelecom, new ShopMapping { Shop = Shop.Ctelecom, LinkColumn = columnIndex.CtelecomLink, ColorColumn = columnIndex.CtelecomColor, Creator = new ShopCreator<CtelecomProvider> { IsActive = shop.Ctelecom.IsActive, Options = new CrawlerOptions { Delay = shop.Ctelecom.TaskDelay, Method = shop.Ctelecom.Method, RepeatCount = shop.Ctelecom.NumberCrawlAttempts, ShowChrome = shop.Ctelecom.ShowChrome, BatchSizeForRunTasks = shop.Ctelecom.BatchSizeForRunTasks } } } },
            { Shop.GooshiOnline, new ShopMapping { Shop = Shop.GooshiOnline, LinkColumn = columnIndex.GooshiOnlineLink, ColorColumn = columnIndex.GooshiOnlineColor, Creator = new ShopCreator<GooshiOnlineProvider> { IsActive = shop.GooshiOnline.IsActive, Options = new CrawlerOptions { Delay = shop.GooshiOnline.TaskDelay, Method = shop.GooshiOnline.Method, RepeatCount = shop.GooshiOnline.NumberCrawlAttempts, ShowChrome = shop.GooshiOnline.ShowChrome, BatchSizeForRunTasks = shop.GooshiOnline.BatchSizeForRunTasks } } } },
            { Shop.Digikala, new ShopMapping { Shop = Shop.Digikala, LinkColumn = columnIndex.DigikalaLink, ColorColumn = columnIndex.DigikalaColor, Creator = new ShopCreator<DigikalaProvider> { IsActive = shop.Digikala.IsActive, Options = new CrawlerOptions { Delay = shop.Digikala.TaskDelay, Method = shop.Digikala.Method, RepeatCount = shop.Digikala.NumberCrawlAttempts, ShowChrome = shop.Digikala.ShowChrome, BatchSizeForRunTasks = shop.Digikala.BatchSizeForRunTasks } } } },
            { Shop.GooshiPlaza, new ShopMapping { Shop = Shop.GooshiPlaza, LinkColumn = columnIndex.GooshiPlazaLink, ColorColumn = columnIndex.GooshiPlazaColor, Creator = new ShopCreator<GooshiPlazaProvider> { IsActive = shop.GooshiPlaza.IsActive, Options = new CrawlerOptions { Delay = shop.GooshiPlaza.TaskDelay, Method = shop.GooshiPlaza.Method, RepeatCount = shop.GooshiPlaza.NumberCrawlAttempts, ShowChrome = shop.GooshiPlaza.ShowChrome, BatchSizeForRunTasks = shop.GooshiPlaza.BatchSizeForRunTasks } } } },
            { Shop.TellStar, new ShopMapping { Shop = Shop.TellStar, LinkColumn = columnIndex.TellStarLink, ColorColumn = columnIndex.TellStarColor, Creator = new ShopCreator<TellStarProvider> { IsActive = shop.TellStar.IsActive, Options = new CrawlerOptions { Delay = shop.TellStar.TaskDelay, Method = shop.TellStar.Method, RepeatCount = shop.TellStar.NumberCrawlAttempts, ShowChrome = shop.TellStar.ShowChrome, BatchSizeForRunTasks = shop.TellStar.BatchSizeForRunTasks } } } },
            { Shop.HamrahSeeb, new ShopMapping { Shop = Shop.HamrahSeeb, LinkColumn = columnIndex.HamrahSeebLink, ColorColumn = columnIndex.HamrahSeebColor, Creator = new ShopCreator<HamrahSeebProvider> { IsActive = shop.HamrahSeeb.IsActive, Options = new CrawlerOptions { Delay = shop.HamrahSeeb.TaskDelay, Method = shop.HamrahSeeb.Method, RepeatCount = shop.HamrahSeeb.NumberCrawlAttempts, ShowChrome = shop.HamrahSeeb.ShowChrome, BatchSizeForRunTasks = shop.HamrahSeeb.BatchSizeForRunTasks } } } },
            { Shop.PershiaMobile, new ShopMapping { Shop = Shop.PershiaMobile, LinkColumn = columnIndex.PershiaMobileLink, ColorColumn = columnIndex.PershiaMobileColor, Creator = new ShopCreator<PershiaMobileProvider> { IsActive = shop.PershiaMobile.IsActive, Options = new CrawlerOptions { Delay = shop.PershiaMobile.TaskDelay, Method = shop.PershiaMobile.Method, RepeatCount = shop.PershiaMobile.NumberCrawlAttempts, ShowChrome = shop.PershiaMobile.ShowChrome, BatchSizeForRunTasks = shop.PershiaMobile.BatchSizeForRunTasks } } } },
            { Shop.SanaHamrah, new ShopMapping { Shop = Shop.SanaHamrah, LinkColumn = columnIndex.SanaHamrahLink, ColorColumn = columnIndex.SanaHamrahColor, Creator = new ShopCreator<SanaHamrahProvider> { IsActive = shop.SanaHamrah.IsActive, Options = new CrawlerOptions { Delay = shop.SanaHamrah.TaskDelay, Method = shop.SanaHamrah.Method, RepeatCount = shop.SanaHamrah.NumberCrawlAttempts, ShowChrome = shop.SanaHamrah.ShowChrome, BatchSizeForRunTasks = shop.SanaHamrah.BatchSizeForRunTasks } } } },
            { Shop.Kalamik, new ShopMapping { Shop = Shop.Kalamik, LinkColumn = columnIndex.KalamikLink, ColorColumn = columnIndex.KalamikColor, Creator = new ShopCreator<KalamikProvider> { IsActive = shop.Kalamik.IsActive, Options = new CrawlerOptions { Delay = shop.Kalamik.TaskDelay, Method = shop.Kalamik.Method, RepeatCount = shop.Kalamik.NumberCrawlAttempts, ShowChrome = shop.Kalamik.ShowChrome, BatchSizeForRunTasks = shop.Kalamik.BatchSizeForRunTasks } } } },
            { Shop.Zitro, new ShopMapping { Shop = Shop.Zitro, LinkColumn = columnIndex.ZitroLinks, ColorColumn = columnIndex.ZitroColor, StatusColumn = columnIndex.ZitroStatus, PartNumberColumn = columnIndex.ZitroPartNumber, GuaranteeColumn = columnIndex.ZitroGuarantee, Creator = new ShopCreator<ZitroProvider> { IsActive = shop.Zitro.IsActive, Options = new CrawlerOptions { Delay = shop.Zitro.TaskDelay, Method = shop.Zitro.Method, RepeatCount = shop.Zitro.NumberCrawlAttempts, ShowChrome = shop.Zitro.ShowChrome, BatchSizeForRunTasks = shop.Zitro.BatchSizeForRunTasks } } } },
            { Shop.OfflinePurchased, new ShopMapping { Shop = Shop.OfflinePurchased, LinkColumn = columnIndex.SnappShopLink, ColorColumn = columnIndex.SnappShopColor, Creator = null } },
            { Shop.OfflineInput1, new ShopMapping { Shop = Shop.OfflineInput1, LinkColumn = columnIndex.SnappShopLink, ColorColumn = columnIndex.SnappShopColor, Creator = null } },
            { Shop.OfflineInput2, new ShopMapping { Shop = Shop.OfflineInput2, LinkColumn = columnIndex.SnappShopLink, ColorColumn = columnIndex.SnappShopColor, Creator = null } },
        };
    }

    public class ShopMapping
    {
        public Shop Shop { get; set; }
        public int LinkColumn { get; set; }
        public int ColorColumn { get; set; }
        public int? StatusColumn { get; set; }
        public int? PartNumberColumn { get; set; }
        public int? GuaranteeColumn { get; set; }
        public ShopCreator? Creator { get; set; }
    }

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
}
