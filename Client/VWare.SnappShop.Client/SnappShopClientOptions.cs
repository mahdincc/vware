namespace VWare.SnappShop.Client;

public sealed class SnappShopClientOptions
{
    public string BaseUrl { get; set; } = "https://apix.snappshop.ir";

    public string AutomationBaseUrl { get; set; } = "https://apix.snappshop.ir/automation/v1";

    /// <summary>
    /// Vendor id / shop code used in SnappShop calls.
    /// </summary>
    public string? VendorId { get; set; } = "q7eWZN";

    /// <summary>
    /// Optional shop code kept for backward compatibility with existing config keys.
    /// </summary>
    public string? ShopCode { get; set; } = "q7eWZN";

    public string Token { get; set; } =
        "REPLACE_WITH_ENV_TOKEN";

    public string? UserAgent { get; set; } = "REPLACE_WITH_UNIQUE_CODE";

    public string? NameInSnappShop { get; set; } = "کوییک سل";

    public SnappShopAuthMode AuthMode { get; set; } = SnappShopAuthMode.TokenOnly;

    public string? OtpPhoneNumber { get; set; }
}
