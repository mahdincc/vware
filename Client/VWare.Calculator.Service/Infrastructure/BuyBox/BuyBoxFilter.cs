namespace VWare.Calculator.Service.Infrastructure.BuyBox;

/// <summary>
/// Filter criteria for Buy Box selection.
/// Specifies which attributes must match for an offer to be considered in the Buy Box competition.
/// </summary>
public class BuyBoxFilter
{
    /// <summary>
    /// Required color name (Persian). If null, color is not filtered.
    /// </summary>
    public string? ColorName { get; set; }

    /// <summary>
    /// Required color value ID. If null, color is not filtered.
    /// </summary>
    public string? ColorValueId { get; set; }

    /// <summary>
    /// Required warranty ID. If null, warranty is not filtered.
    /// </summary>
    public string? WarrantyId { get; set; }

    /// <summary>
    /// Minimum warranty months required. If null, no minimum warranty.
    /// </summary>
    public int? MinWarrantyMonths { get; set; }

    /// <summary>
    /// Required shipping type. If null, shipping is not filtered.
    /// Values: "Express", "Standard", "Economical"
    /// </summary>
    public string? ShippingType { get; set; }

    /// <summary>
    /// Whether FBM shipping is required.
    /// </summary>
    public bool? RequireFbm { get; set; }

    /// <summary>
    /// Minimum seller rating required (excellent, very-good, good, average).
    /// </summary>
    public string? MinVendorRate { get; set; }

    /// <summary>
    /// Whether to exclude VWare's own offers from comparison.
    /// </summary>
    public bool ExcludeVWare { get; set; }

    /// <summary>
    /// Whether to only include offers with stock > 0.
    /// Default is true.
    /// </summary>
    public bool RequireInStock { get; set; } = true;
}
