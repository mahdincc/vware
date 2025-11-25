using System.Text.RegularExpressions;
using Microsoft.Extensions.Options;
using SnappShopAdmin.Options;
using SnappShopAdmin.Services;

namespace VWare.SnappShop.Client;

public sealed class SnappShopClient : ISnappShopClient
{
    private readonly SnappShopClientOptions _options;
    private readonly ProductService _productService;

    public SnappShopClient(IOptions<SnappShopClientOptions> options)
        : this(options.Value)
    {
    }

    public SnappShopClient(SnappShopClientOptions options)
    {
        _options = options ?? throw new ArgumentNullException(nameof(options));

        var adminOptions = new SnappShopOptions
        {
            BaseUrl = _options.BaseUrl ?? "https://apix.snappshop.ir",
            Token = _options.Token ?? string.Empty,
            VendorId = _options.VendorId ?? _options.ShopCode ?? string.Empty
        };

        _productService = new ProductService(adminOptions);
    }

    public async Task<string?> GetPublicProductLinkByEditUrlAsync(string editUrl)
    {
        if (string.IsNullOrWhiteSpace(editUrl))
            return null;

        var productId = ParseProductKeyFromEditUrl(editUrl) ?? ExtractProductId(editUrl);
        if (string.IsNullOrWhiteSpace(productId))
            return null;

        return await GetPublicProductLinkByProductIdAsync(productId);
    }

    public async Task<string?> GetPublicProductLinkByProductIdAsync(string productId)
    {
        if (string.IsNullOrWhiteSpace(productId))
            return null;

        var token = _options.Token;
        var shopCode = _options.ShopCode ?? _options.VendorId;

        if (string.IsNullOrWhiteSpace(token) || string.IsNullOrWhiteSpace(shopCode))
            return null;

        var result = await _productService.ProductInfoAsync(token, shopCode, productId);
        if (result == null || result.IsFailed || result.Value?.Data == null)
            return null;

        var url = result.Value.Data.Url;
        if (string.IsNullOrWhiteSpace(url))
            return null;

        // Normalize to absolute if needed
        if (!Uri.IsWellFormedUriString(url, UriKind.Absolute))
        {
            var baseUri = new Uri("https://snappshop.ir");
            url = new Uri(baseUri, url).ToString();
        }

        return url;
    }

    private static string? ExtractProductId(string editUrl)
    {
        if (!Uri.TryCreate(editUrl, UriKind.RelativeOrAbsolute, out var uri))
            return null;

        // Prefer query parameters
        var query = uri.Query?.TrimStart('?');
        if (!string.IsNullOrWhiteSpace(query))
        {
            var parts = query.Split('&', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
            foreach (var part in parts)
            {
                var kv = part.Split('=', 2);
                if (kv.Length == 2)
                {
                    var key = kv[0].ToLowerInvariant();
                    if (key is "id" or "productid" or "product_id" or "inventoryproductid" or "inventory_product_id")
                    {
                        var val = kv[1];
                        if (!string.IsNullOrWhiteSpace(val))
                            return val;
                    }
                }
            }
        }

        // Fallback: take the last path segment that looks like an id
        var path = uri.IsAbsoluteUri ? uri.AbsolutePath : uri.OriginalString;
        var segments = path.Split('/', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        for (var i = segments.Length - 1; i >= 0; i--)
        {
            var seg = segments[i];
            if (string.IsNullOrWhiteSpace(seg))
                continue;

            if (Regex.IsMatch(seg, "^[A-Za-z0-9_-]+$"))
                return seg;
        }

        return null;
    }

    private static string? ParseProductKeyFromEditUrl(string editUrl)
    {
        if (!Uri.TryCreate(editUrl, UriKind.RelativeOrAbsolute, out var uri))
            return null;

        var path = uri.IsAbsoluteUri ? uri.AbsolutePath : editUrl;
        var segments = path.Split('/', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        for (var i = 0; i < segments.Length; i++)
        {
            if (!segments[i].Equals("edit-product", StringComparison.OrdinalIgnoreCase))
                continue;

            if (i + 1 < segments.Length)
            {
                var key = segments[i + 1];
                return string.IsNullOrWhiteSpace(key) ? null : key;
            }
        }

        return null;
    }
}
