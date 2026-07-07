/*
 * SnappShop auth consolidation (Codex):
 * - Auth providers: Token (SnappShopTokenAuthProvider), OTP (SnappShopOtpAuthProvider using SnappShopAdmin LoginService), and composite TokenThenOtp.
 * - SnappShopClient now depends on ISnappShopAuthProvider (token/vendor/shop/baseUrl/user-agent supplied) before calling SnappShopAdmin ProductService.
 * - Uses Vendor Inventory API (vendors/v1) which provides richer product data including color, warranty, category, brand.
 * - Parsing edit URLs /inventory/edit-product/{key} remains; public URL is derived from ProductInfo.Url and normalized to snappshop.ir if relative.
 * - VWare.SnappShop.Service can keep token-based config; interactive tools can switch AuthMode via SnappShopClientOptions.
 */
using System.Text.RegularExpressions;
using System.Linq;
using Microsoft.Extensions.Options;
using SnappShopAdmin.Options;
using VendorInventoryProductService = SnappShopAdmin.Services.ProductService;

namespace VWare.SnappShop.Client;

public sealed class SnappShopClient : ISnappShopClient
{
    private readonly VendorInventoryProductService _productService;
    private readonly ISnappShopAuthProvider _authProvider;
    private readonly SnappShopClientOptions _options;

    public SnappShopClient(ISnappShopAuthProvider authProvider, IOptions<SnappShopClientOptions> options)
        : this(authProvider, options.Value)
    {
    }

    public SnappShopClient(ISnappShopAuthProvider authProvider, SnappShopClientOptions options)
    {
        _authProvider = authProvider ?? throw new ArgumentNullException(nameof(authProvider));
        _options = options;

        var adminOptions = new SnappShopOptions
        {
            BaseUrl = authProvider.BaseUrl ?? "https://apix.snappshop.ir",
            AutomationBaseUrl = options.AutomationBaseUrl ?? "https://apix.snappshop.ir/automation/v1",
            Token = string.Empty,
            VendorId = authProvider.VendorId ?? authProvider.ShopCode ?? "q7eWZN",
            ShopCode = authProvider.ShopCode ?? authProvider.VendorId ?? "q7eWZN",
            UserAgent = authProvider.UserAgent ?? "REPLACE_WITH_UNIQUE_CODE",
            NameInSnappShop = options.NameInSnappShop ?? "کوییک سل"
        };

        _productService = new VendorInventoryProductService(adminOptions);
    }

    public async Task<string?> GetPublicProductLinkByEditUrlAsync(string editUrl)
    {
        Console.WriteLine($"[SnappShopClient] editUrl = {editUrl}");

        if (string.IsNullOrWhiteSpace(editUrl))
        {
            Console.WriteLine("[SnappShopClient] editUrl is null/empty.");
            return null;
        }

        try
        {
            var productId = ParseProductKeyFromEditUrl(editUrl) ?? ExtractProductId(editUrl);
            Console.WriteLine($"[SnappShopClient] parsed key = {productId ?? "<null>"}");

            if (string.IsNullOrWhiteSpace(productId))
            {
                Console.WriteLine("[SnappShopClient] Unable to parse product key from edit URL.");
                return null;
            }

            // Up to two attempts: first with current auth state, second after handling unauthorized (OTP) if supported.
            for (var attempt = 1; attempt <= 2; attempt++)
            {
                Console.WriteLine($"[SnappShopClient] Attempt {attempt} with auth provider = {_authProvider.GetType().Name}");
                await _authProvider.EnsureAuthenticatedAsync();

                Console.WriteLine("[SnappShopClient] Calling SnappShopAdmin product info API...");
                var (publicLink, unauthorized) = await GetPublicProductLinkByProductIdInternalAsync(productId);

                if (!unauthorized)
                {
                    Console.WriteLine(publicLink is null
                        ? "[SnappShopClient] No public URL returned from ProductInfo."
                        : $"[SnappShopClient] public product URL = {publicLink}");
                    return publicLink;
                }

                // Unauthorized path: if supported, trigger OTP / fallback once then retry.
                if (attempt == 1 && _authProvider.SupportsOtp)
                {
                    Console.WriteLine("[SnappShopClient] Detected login-required error. Calling authProvider.HandleUnauthorizedAsync(...)");
                    await _authProvider.HandleUnauthorizedAsync("unauthorized");
                    continue;
                }

                // If we reach here, either no OTP support or already retried.
                Console.WriteLine("[SnappShopClient] All attempts failed or no OTP support.");
                return null;
            }

            return null;
        }
        catch (Exception ex)
        {
            Console.WriteLine($"[SnappShopClient] ERROR in GetPublicProductLinkByEditUrlAsync: {ex}");
            return null;
        }
    }

    public async Task<string?> GetPublicProductLinkByProductIdAsync(string productId)
    {
        var (url, unauthorized) = await GetPublicProductLinkByProductIdInternalAsync(productId);
        return unauthorized ? null : url;
    }

    public async Task<VendorProductsPage> GetVendorProductsAsync(string vendorId, int page)
    {
        if (page <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(page), "Page must be >= 1.");
        }

        var effectiveVendorId = string.IsNullOrWhiteSpace(vendorId)
            ? _authProvider.VendorId ?? _authProvider.ShopCode ?? _options.VendorId ?? _options.ShopCode
            : vendorId.Trim();

        if (string.IsNullOrWhiteSpace(effectiveVendorId))
        {
            Console.WriteLine("[SnappShopClient] Vendor id is missing for product list.");
            return VendorProductsPage.Empty;
        }

        try
        {
            for (var attempt = 1; attempt <= 2; attempt++)
            {
                await _authProvider.EnsureAuthenticatedAsync();
                var token = await _authProvider.GetAccessTokenAsync();
                if (string.IsNullOrWhiteSpace(token))
                {
                    Console.WriteLine("[SnappShopClient] Access token is missing for product list.");
                    return VendorProductsPage.Empty;
                }

                Console.WriteLine($"[SnappShopClient] Fetching vendor products page={page}, vendor={effectiveVendorId}");
                var result = await _productService.ProductListAsync(token, effectiveVendorId, page);

                if (!result.IsFailed && result.Value != null)
                {
                    return MapVendorProducts(result.Value);
                }

                var errors = result.Errors?.Count > 0
                    ? string.Join(";", result.Errors.Select(e => e.ToString()))
                    : "Unknown error";
                Console.WriteLine($"[SnappShopClient] Product list failed. Errors={errors}");

                if (LooksLikeLoginRequired(errors) && attempt == 1 && _authProvider.SupportsOtp)
                {
                    Console.WriteLine("[SnappShopClient] Product list indicates login is required. Retrying after auth.");
                    await _authProvider.HandleUnauthorizedAsync("unauthorized");
                    continue;
                }

                return VendorProductsPage.Empty;
            }
        }
        catch (Exception ex)
        {
            Console.WriteLine($"[SnappShopClient] ERROR in GetVendorProductsAsync: {ex}");
        }

        return VendorProductsPage.Empty;
    }

    private static string? ExtractProductId(string editUrl)
    {
        if (!Uri.TryCreate(editUrl, UriKind.RelativeOrAbsolute, out var uri))
            return null;

        // Prefer query parameters (only for absolute URIs)
        if (uri.IsAbsoluteUri)
        {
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

    private async Task<(string? Url, bool Unauthorized)> GetPublicProductLinkByProductIdInternalAsync(string productId)
    {
        if (string.IsNullOrWhiteSpace(productId))
            return (null, false);

        var token = await _authProvider.GetAccessTokenAsync();
        var shopCode = _authProvider.ShopCode ?? _authProvider.VendorId;

        if (string.IsNullOrWhiteSpace(token) || string.IsNullOrWhiteSpace(shopCode))
            return (null, false);

        Console.WriteLine($"[SnappShopClient] ProductInfoAsync productId={productId}, shopCode={shopCode}");

        var result = await _productService.ProductInfoAsync(token, shopCode, productId);
        if (result == null)
        {
            Console.WriteLine("[SnappShopClient] ProductInfoAsync result is null.");
            return (null, false);
        }

        if (result.IsFailed)
        {
            var errs = string.Join(";", result.Errors.Select(e => e.ToString()));
            Console.WriteLine($"[SnappShopClient] ProductInfoAsync failed. Errors={errs}");

            var unauthorized = LooksLikeLoginRequired(errs);
            if (unauthorized)
            {
                Console.WriteLine("[SnappShopClient] ProductInfoAsync indicates login is required.");
            }
            return (null, unauthorized);
        }

        if (result.Value?.Data == null)
        {
            Console.WriteLine("[SnappShopClient] ProductInfoAsync returned no data.");
            return (null, false);
        }

        var data = result.Value.Data;
        Console.WriteLine($"[SnappShopClient] ProductInfo data: id={data.Id}, sku={data.Sku}, url={data.Url}, product_number={data.ProductNumber}");

        // Try to get URL from response
        if (!string.IsNullOrWhiteSpace(data.Url))
        {
            var url = data.Url;
            // Normalize to absolute if needed
            if (!Uri.IsWellFormedUriString(url, UriKind.Absolute))
            {
                url = $"https://snappshop.ir{url}";
            }
            Console.WriteLine($"[SnappShopClient] Got URL from API: {url}");
            return (url, false);
        }

        // Try to construct URL from product_number
        if (data.ProductNumber > 0)
        {
            var url = $"https://snappshop.ir/product/snp-{data.ProductNumber}";
            Console.WriteLine($"[SnappShopClient] Constructed URL from product_number: {url}");
            return (url, false);
        }

        Console.WriteLine("[SnappShopClient] Cannot construct public URL - no URL or product_number available.");
        return (null, false);
    }

    private static VendorProductsPage MapVendorProducts(SnappShopAdmin.Models.ProductListModel model)
    {
        var products = model.Data?
            .Where(item => item != null)
            .Select(item => new VendorProduct
            {
                Id = item.Id ?? string.Empty,
                Sku = item.Sku,
                Title = item.Title,
                TitleEn = item.TitleEn,
                ProductNumber = item.ProductNumber,
                Url = item.Url,
                Warranty = item.Warranty != null
                    ? new VendorProductWarranty
                    {
                        Id = item.Warranty.Id,
                        Title = item.Warranty.Title,
                        CompanyTitle = item.Warranty.CompanyTitle,
                        Duration = item.Warranty.Duration
                    }
                    : null,
                Category = item.Category != null
                    ? new VendorProductCategory
                    {
                        Id = item.Category.Id,
                        Title = item.Category.Title
                    }
                    : null,
                Brand = item.Brand != null
                    ? new VendorProductBrand
                    {
                        Id = item.Brand.Id,
                        Title = item.Brand.Title,
                        TitleEn = item.Brand.TitleEn
                    }
                    : null,
                VariationAttributes = item.VariationAttributes?
                    .Where(attr => attr != null)
                    .Select(attr => new VendorProductVariationAttribute
                    {
                        AttributeTitle = attr.Attribute?.Title,
                        ValueTitle = attr.Value?.Title
                    })
                    .ToList()
            })
            .ToList() ?? new List<VendorProduct>();

        var pagination = model.Meta?.Pagination;
        var currentPage = pagination?.CurrentPage ?? 0;
        var totalPages = pagination?.TotalPages ?? 0;

        return new VendorProductsPage(products, currentPage, totalPages);
    }

    private static bool LooksLikeLoginRequired(string message)
    {
        if (string.IsNullOrWhiteSpace(message))
            return false;

        // Rate limiting is NOT a login error - don't retry auth for it
        if (message.Contains("211011") || message.Contains("بیش از حد"))
            return false;

        var lower = message.ToLowerInvariant();
        return lower.Contains("عدم دسترسی")
            || lower.Contains("لاگین")
            || lower.Contains("login")
            || lower.Contains("unauthorized");
    }
}
