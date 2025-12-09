using Domains.Enums;

namespace Domains.Models.Calculator;

public class ExcelSettingsModel
{
    public bool? Active { get; set; } = null;
    public int? RepetitionPerDayInMinutes { get; set; } = null;
    public int? CrawlAndStoreRepetitionInMinutes { get; set; } = null;
    public int? SnappShopUpdateRepetitionInMinutes { get; set; } = null;
    public decimal? MinimumProfitPercentage { get; set; } = null;
    public decimal? MaximumProfitPercentage { get; set; } = null;
    public decimal? DiscountPercentage { get; set; } = null;
    public decimal? Commission { get; set; } = null;
    public long? DeliveryCost { get; set; } = null;
    public long? PriceBalanceUnit { get; set; } = null;
    public bool? UseFixPrice { get; set; } = null;
    public bool? OnlyBoxMode { get; set; } = null;
    public int? Stock { get; set; } = null;
    public CalculatorType? Type { get; set; } = null;
}
