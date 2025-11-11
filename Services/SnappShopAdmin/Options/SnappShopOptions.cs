using System.Diagnostics.CodeAnalysis;

namespace SnappShopAdmin.Options;

public sealed class SnappShopOptions
{
    public string BaseUrl { get; set; } = "https://apix.snappshop.ir";

    public string VendorId { get; set; } = string.Empty;

    [StringSyntax(StringSyntaxAttribute.Uri)]
    public string Token { get; set; } = string.Empty;
}
