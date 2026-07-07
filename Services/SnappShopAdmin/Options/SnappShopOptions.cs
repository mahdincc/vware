using System.Diagnostics.CodeAnalysis;

namespace SnappShopAdmin.Options;

public sealed class SnappShopOptions
{
    public string BaseUrl { get; set; } = "https://apix.snappshop.ir";

    public string AutomationBaseUrl { get; set; } = "https://apix.snappshop.ir/automation/v1";

    public string VendorId { get; set; } = "q7eWZN";

    public string ShopCode { get; set; } = "q7eWZN";

    public string UserAgent { get; set; } = "REPLACE_WITH_UNIQUE_CODE";

    public string NameInSnappShop { get; set; } = "کوییک سل";

    [StringSyntax(StringSyntaxAttribute.Uri)]
    public string Token { get; set; } =
        "REPLACE_WITH_ENV_TOKEN";
}
