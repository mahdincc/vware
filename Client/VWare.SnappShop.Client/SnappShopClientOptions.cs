namespace VWare.SnappShop.Client;

public sealed class SnappShopClientOptions
{
    public string BaseUrl { get; set; } = "https://apix.snappshop.ir";

    /// <summary>
    /// Vendor id / shop code used in SnappShop calls.
    /// </summary>
    public string? VendorId { get; set; }

    /// <summary>
    /// Optional shop code kept for backward compatibility with existing config keys.
    /// </summary>
    public string? ShopCode { get; set; }

    public string Token { get; set; } = string.Empty;

    public string? UserAgent { get; set; }

    public SnappShopAuthMode AuthMode { get; set; } = SnappShopAuthMode.TokenOnly;

    public string? OtpPhoneNumber { get; set; }
}
