using System.Text.Json;
using System.Text.Json.Serialization;
using Serilog;

namespace VWare.Calculator.Service.Infrastructure.BuyBox;

/// <summary>
/// Parses SnappShop Product API v2 response to extract Buy Box offers.
/// </summary>
public static class BuyBoxApiParser
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNameCaseInsensitive = true
    };

    /// <summary>
    /// Parses a SnappShop API response JSON and extracts all Buy Box offers.
    /// </summary>
    /// <param name="json">Raw JSON response from SnappShop products/v2 endpoint.</param>
    /// <param name="vwareVendorId">VWare's vendor ID for identification.</param>
    /// <param name="vwareVendorNames">VWare's vendor names for identification.</param>
    /// <returns>List of parsed Buy Box offers.</returns>
    public static List<BuyBoxOffer> ParseApiResponse(
        string json,
        string? vwareVendorId = null,
        IEnumerable<string>? vwareVendorNames = null)
    {
        var offers = new List<BuyBoxOffer>();

        try
        {
            using var doc = JsonDocument.Parse(json);
            var root = doc.RootElement;

            // Check for success status
            if (!root.TryGetProperty("status", out var statusProp) || !statusProp.GetBoolean())
            {
                return offers;
            }

            if (!root.TryGetProperty("data", out var data))
            {
                return offers;
            }

            // Build vendor lookup
            var vendorLookup = BuildVendorLookup(data);

            // Build warranty lookup
            var warrantyLookup = BuildWarrantyLookup(data);

            // Build color lookup from configurable_attribute
            var colorLookup = BuildColorLookup(data);

            // Parse variants
            if (!data.TryGetProperty("variants", out var variants))
            {
                return offers;
            }

            foreach (var variant in variants.EnumerateArray())
            {
                var variationId = variant.TryGetProperty("variation_id", out var vidProp)
                    ? vidProp.GetString()
                    : null;

                // Get color info for this variant
                string? colorValueId = null;
                string? colorName = null;

                if (variant.TryGetProperty("attribute_ids", out var attrIds))
                {
                    foreach (var attr in attrIds.EnumerateArray())
                    {
                        if (attr.TryGetProperty("attribute_value_id", out var avIdProp))
                        {
                            var avId = avIdProp.GetString();
                            if (avId != null && colorLookup.TryGetValue(avId, out var color))
                            {
                                colorValueId = avId;
                                colorName = color;
                                break;
                            }
                        }
                    }
                }

                // Parse vendors (sellers)
                if (!variant.TryGetProperty("vendor", out var vendors))
                {
                    continue;
                }

                foreach (var vendor in vendors.EnumerateArray())
                {
                    var offer = ParseVendorOffer(
                        vendor,
                        vendorLookup,
                        warrantyLookup,
                        variationId,
                        colorValueId,
                        colorName,
                        vwareVendorId,
                        vwareVendorNames);

                    if (offer != null)
                    {
                        offers.Add(offer);
                    }
                }
            }
        }
        catch (JsonException ex)
        {
            Log.Warning(ex, "Failed to parse BuyBox API response JSON");
        }

        return offers;
    }

    /// <summary>
    /// Parses offers for a specific variation ID only.
    /// </summary>
    public static List<BuyBoxOffer> ParseVariation(
        string json,
        string variationId,
        string? vwareVendorId = null,
        IEnumerable<string>? vwareVendorNames = null)
    {
        var allOffers = ParseApiResponse(json, vwareVendorId, vwareVendorNames);
        return allOffers.Where(o =>
            string.Equals(o.VariationId, variationId, StringComparison.OrdinalIgnoreCase)).ToList();
    }

    /// <summary>
    /// Parses offers for a specific color only.
    /// </summary>
    public static List<BuyBoxOffer> ParseByColor(
        string json,
        string colorName,
        string? vwareVendorId = null,
        IEnumerable<string>? vwareVendorNames = null)
    {
        var allOffers = ParseApiResponse(json, vwareVendorId, vwareVendorNames);
        var normalizedColor = VariantKeyBuilder.NormalizeColor(colorName);

        return allOffers.Where(o =>
        {
            var offerColor = VariantKeyBuilder.NormalizeColor(o.ColorName);
            return string.Equals(offerColor, normalizedColor, StringComparison.OrdinalIgnoreCase);
        }).ToList();
    }

    private static BuyBoxOffer? ParseVendorOffer(
        JsonElement vendor,
        Dictionary<string, VendorInfo> vendorLookup,
        Dictionary<string, WarrantyInfo> warrantyLookup,
        string? variationId,
        string? colorValueId,
        string? colorName,
        string? vwareVendorId,
        IEnumerable<string>? vwareVendorNames)
    {
        var vendorProductInfoId = vendor.TryGetProperty("vendor_product_info_id", out var vpiProp)
            ? vpiProp.GetString() ?? ""
            : "";

        var vendorId = vendor.TryGetProperty("vendor_id", out var vidProp)
            ? vidProp.GetString() ?? ""
            : "";

        var price = vendor.TryGetProperty("price", out var priceProp)
            ? priceProp.GetDecimal()
            : 0m;

        var specialPrice = vendor.TryGetProperty("special_price", out var spProp)
            ? spProp.GetDecimal()
            : 0m;

        var discountPercent = vendor.TryGetProperty("special_price_percent_discount", out var dpProp)
            ? dpProp.GetDecimal()
            : 0m;

        var stock = vendor.TryGetProperty("stock", out var stockProp)
            ? stockProp.GetInt32()
            : 0;

        var vendorRate = vendor.TryGetProperty("vendor_rate", out var vrProp)
            ? vrProp.GetString()
            : null;

        var warrantyId = vendor.TryGetProperty("warranty_id", out var wiProp)
            ? wiProp.GetString()
            : null;

        // Get vendor name from lookup
        var vendorName = vendorLookup.TryGetValue(vendorId, out var vi)
            ? vi.Title
            : "Unknown";

        // Get warranty info from lookup
        WarrantyInfo? warranty = null;
        if (warrantyId != null)
        {
            warrantyLookup.TryGetValue(warrantyId, out warranty);
        }

        // Parse shipment info
        bool hasExpress = false, hasStandard = false, hasFbm = false;
        int fbmPercent = 0;

        if (vendor.TryGetProperty("shipment", out var shipment))
        {
            if (shipment.TryGetProperty("asap", out var asap))
            {
                hasExpress = asap.TryGetProperty("enabled", out var en) && en.GetBoolean();
            }
            if (shipment.TryGetProperty("normal", out var normal))
            {
                hasStandard = normal.TryGetProperty("enabled", out var en) && en.GetBoolean();
            }
            if (shipment.TryGetProperty("fbm", out var fbm))
            {
                hasFbm = fbm.TryGetProperty("enabled", out var en) && en.GetBoolean();
                if (fbm.TryGetProperty("fbm_percent", out var pct))
                {
                    fbmPercent = pct.GetInt32();
                }
            }
        }

        // Check if this is VWare
        var isVWare = IsVWareVendor(vendorId, vendorName, vwareVendorId, vwareVendorNames);

        return new BuyBoxOffer
        {
            VendorProductInfoId = vendorProductInfoId,
            VendorId = vendorId,
            VendorName = vendorName,
            Price = price,
            SpecialPrice = specialPrice > 0 ? specialPrice : null,
            DiscountPercent = discountPercent,
            Stock = stock,
            VendorRate = vendorRate,
            WarrantyId = warrantyId,
            WarrantyName = warranty?.Name,
            WarrantyMonths = warranty?.DurationMonths,
            HasExpressShipping = hasExpress,
            HasStandardShipping = hasStandard,
            HasFbmShipping = hasFbm,
            FbmPercent = fbmPercent,
            IsVWare = isVWare,
            VariationId = variationId,
            ColorValueId = colorValueId,
            ColorName = colorName
        };
    }

    private static Dictionary<string, VendorInfo> BuildVendorLookup(JsonElement data)
    {
        var lookup = new Dictionary<string, VendorInfo>(StringComparer.OrdinalIgnoreCase);

        if (!data.TryGetProperty("vendors", out var vendors))
        {
            return lookup;
        }

        foreach (var vendor in vendors.EnumerateArray())
        {
            var id = vendor.TryGetProperty("id", out var idProp) ? idProp.GetString() : null;
            var title = vendor.TryGetProperty("title", out var titleProp) ? titleProp.GetString() : null;
            var titleEn = vendor.TryGetProperty("title_en", out var titleEnProp) ? titleEnProp.GetString() : null;

            if (!string.IsNullOrEmpty(id))
            {
                lookup[id] = new VendorInfo
                {
                    Id = id,
                    Title = title ?? "Unknown",
                    TitleEn = titleEn
                };
            }
        }

        return lookup;
    }

    private static Dictionary<string, WarrantyInfo> BuildWarrantyLookup(JsonElement data)
    {
        var lookup = new Dictionary<string, WarrantyInfo>(StringComparer.OrdinalIgnoreCase);

        if (!data.TryGetProperty("warranties", out var warranties))
        {
            return lookup;
        }

        foreach (var warranty in warranties.EnumerateArray())
        {
            var id = warranty.TryGetProperty("id", out var idProp) ? idProp.GetString() : null;
            var name = warranty.TryGetProperty("name", out var nameProp) ? nameProp.GetString() : null;
            var duration = warranty.TryGetProperty("duration", out var durProp) ? durProp.GetString() : null;

            if (!string.IsNullOrEmpty(id))
            {
                lookup[id] = new WarrantyInfo
                {
                    Id = id,
                    Name = name ?? "",
                    Duration = duration ?? "",
                    DurationMonths = ParseWarrantyMonths(duration)
                };
            }
        }

        return lookup;
    }

    private static Dictionary<string, string> BuildColorLookup(JsonElement data)
    {
        var lookup = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

        if (!data.TryGetProperty("configurable_attribute", out var attrs))
        {
            return lookup;
        }

        foreach (var attr in attrs.EnumerateArray())
        {
            if (attr.TryGetProperty("type", out var typeProp) &&
                typeProp.GetString() == "color" &&
                attr.TryGetProperty("value", out var value))
            {
                var id = value.TryGetProperty("id", out var idProp) ? idProp.GetString() : null;
                var title = value.TryGetProperty("title", out var titleProp) ? titleProp.GetString() : null;

                if (!string.IsNullOrEmpty(id) && !string.IsNullOrEmpty(title))
                {
                    lookup[id] = title;
                }
            }
        }

        return lookup;
    }

    private static int? ParseWarrantyMonths(string? duration)
    {
        if (string.IsNullOrWhiteSpace(duration)) return null;

        // Extract number from strings like "18 ماه", "6 ماه", "1 ماه"
        var match = System.Text.RegularExpressions.Regex.Match(duration, @"(\d+)");
        if (match.Success && int.TryParse(match.Groups[1].Value, out var months))
        {
            return months;
        }

        return null;
    }

    private static bool IsVWareVendor(
        string vendorId,
        string vendorName,
        string? vwareVendorId,
        IEnumerable<string>? vwareVendorNames)
    {
        // Check by ID
        if (!string.IsNullOrEmpty(vwareVendorId) &&
            string.Equals(vendorId, vwareVendorId, StringComparison.OrdinalIgnoreCase))
        {
            return true;
        }

        // Check by name
        if (vwareVendorNames != null)
        {
            foreach (var name in vwareVendorNames)
            {
                if (vendorName.Contains(name, StringComparison.OrdinalIgnoreCase))
                {
                    return true;
                }
            }
        }

        return false;
    }

    private class VendorInfo
    {
        public string Id { get; set; } = "";
        public string Title { get; set; } = "";
        public string? TitleEn { get; set; }
    }

    private class WarrantyInfo
    {
        public string Id { get; set; } = "";
        public string Name { get; set; } = "";
        public string Duration { get; set; } = "";
        public int? DurationMonths { get; set; }
    }
}
