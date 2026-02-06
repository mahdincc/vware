using Domains.Models.Calculator;

namespace VWare.Calculator.Service.Infrastructure.BuyBox;

/// <summary>
/// Configuration settings for Buy Box selection and pricing.
/// Loaded from appsettings.json.
/// </summary>
public class BuyBoxConfiguration
{
    /// <summary>
    /// Minimum profit percentage required (e.g., 7 for 7% minimum margin).
    /// </summary>
    public decimal MinimumProfitPercentage { get; set; } = 7m;

    /// <summary>
    /// Maximum profit percentage cap (e.g., 7 for 7% max margin).
    /// </summary>
    public decimal MaximumProfitPercentage { get; set; } = 7m;

    /// <summary>
    /// Commission rate charged by SnappShop (e.g., 2.15 for 2.15%).
    /// </summary>
    public decimal CommissionRate { get; set; } = 2.15m;

    /// <summary>
    /// Infrastructure fee rate charged by SnappShop (e.g., 0.25 for 0.25%).
    /// </summary>
    public decimal InfrastructureFeeRate { get; set; } = 0.25m;

    /// <summary>
    /// Delivery cost in Toman.
    /// </summary>
    public decimal DeliveryCost { get; set; } = 150000m;

    /// <summary>
    /// Amount to undercut Buy Box winner by (in Toman).
    /// </summary>
    public decimal UndercutAmount { get; set; } = 5000m;

    /// <summary>
    /// Rounding unit for final price (e.g., 1000 to round to nearest 1000).
    /// </summary>
    public decimal RoundPriceUnit { get; set; } = 1000m;

    /// <summary>
    /// VWare vendor ID on SnappShop.
    /// </summary>
    public string VWareVendorId { get; set; } = "q7eWZN";

    /// <summary>
    /// VWare vendor name variations for matching.
    /// </summary>
    public List<string> VWareVendorNames { get; set; } = new() { "کوییک سل", "quicksell", "vware" };

    /// <summary>
    /// Category-specific pricing profiles loaded from Settings:Calculator:SnappShop:CategoryPricing:CategoryProfiles.
    /// </summary>
    public List<CategoryPricingProfile> CategoryProfiles { get; set; } = new();
}
