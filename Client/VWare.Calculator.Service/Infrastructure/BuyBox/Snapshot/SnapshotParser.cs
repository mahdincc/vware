using System.Text.Json;

namespace VWare.Calculator.Service.Infrastructure.BuyBox.Snapshot;

/// <summary>
/// Parses raw SnappShop JSON into a MarketSnapshot with robust missing-field defaults.
/// Uses existing BuyBoxApiParser for the core parsing logic.
/// </summary>
public static class SnapshotParser
{
    /// <summary>
    /// Parses raw JSON into a MarketSnapshot.
    /// </summary>
    /// <param name="json">Raw JSON from SnappShop API.</param>
    /// <param name="key">Product key for filtering.</param>
    /// <param name="config">BuyBox configuration for VWare identification.</param>
    /// <returns>Parsed market snapshot.</returns>
    public static MarketSnapshot Parse(string json, ProductKey key, BuyBoxConfiguration config)
    {
        return Parse(json, key, config, DateTimeOffset.UtcNow);
    }

    /// <summary>
    /// Parses raw JSON into a MarketSnapshot with explicit capture time.
    /// </summary>
    /// <param name="json">Raw JSON from SnappShop API.</param>
    /// <param name="key">Product key for filtering.</param>
    /// <param name="config">BuyBox configuration for VWare identification.</param>
    /// <param name="capturedAt">When the snapshot was captured.</param>
    /// <returns>Parsed market snapshot.</returns>
    public static MarketSnapshot Parse(
        string json,
        ProductKey key,
        BuyBoxConfiguration config,
        DateTimeOffset capturedAt)
    {
        if (string.IsNullOrWhiteSpace(json))
        {
            return MarketSnapshot.Empty(key, capturedAt);
        }

        try
        {
            // Parse all offers using existing BuyBoxApiParser
            var allOffers = BuyBoxApiParser.ParseApiResponse(
                json,
                config.VWareVendorId,
                config.VWareVendorNames);

            // Apply variant filtering
            var filteredOffers = ApplyVariantFilter(allOffers, key);

            // Try to extract declared BuyBox offer ID from raw JSON
            var declaredBuyBoxId = ExtractDeclaredBuyBoxOfferId(json);

            return new MarketSnapshot
            {
                Key = key,
                Offers = filteredOffers,
                CapturedAt = capturedAt,
                DeclaredBuyBoxOfferId = declaredBuyBoxId
            };
        }
        catch (JsonException)
        {
            // Return empty snapshot on parse error - robust default
            return MarketSnapshot.Empty(key, capturedAt);
        }
        catch (Exception)
        {
            // Return empty snapshot for any unexpected error - robust default
            return MarketSnapshot.Empty(key, capturedAt);
        }
    }

    /// <summary>
    /// Applies variant filtering based on the product key.
    /// Priority: VariationId > ColorName > No filter
    /// </summary>
    private static List<BuyBoxOffer> ApplyVariantFilter(List<BuyBoxOffer> offers, ProductKey key)
    {
        // If VariationId is specified, filter by exact variation ID match
        if (!string.IsNullOrWhiteSpace(key.VariationId))
        {
            return offers
                .Where(o => string.Equals(o.VariationId, key.VariationId, StringComparison.OrdinalIgnoreCase))
                .ToList();
        }

        // If ColorName is specified, filter by normalized color
        if (!string.IsNullOrWhiteSpace(key.ColorName))
        {
            var normalizedFilterColor = VariantKeyBuilder.NormalizeColor(key.ColorName);
            return offers
                .Where(o =>
                {
                    var normalizedOfferColor = VariantKeyBuilder.NormalizeColor(o.ColorName);
                    return string.Equals(normalizedOfferColor, normalizedFilterColor, StringComparison.OrdinalIgnoreCase);
                })
                .ToList();
        }

        // No variant filter - return all offers
        return offers;
    }

    /// <summary>
    /// Attempts to extract the declared BuyBox offer ID from the raw JSON.
    /// Returns null if not found or on any error.
    /// </summary>
    private static string? ExtractDeclaredBuyBoxOfferId(string json)
    {
        try
        {
            using var doc = JsonDocument.Parse(json);
            var root = doc.RootElement;

            // Try common paths where buybox info might be declared
            // Path 1: data.buybox.vendor_product_info_id
            if (root.TryGetProperty("data", out var data))
            {
                if (data.TryGetProperty("buybox", out var buybox))
                {
                    if (buybox.TryGetProperty("vendor_product_info_id", out var vpiId))
                    {
                        return vpiId.GetString();
                    }
                }

                // Path 2: data.buy_box_vendor_product_info_id
                if (data.TryGetProperty("buy_box_vendor_product_info_id", out var buyBoxVpi))
                {
                    return buyBoxVpi.GetString();
                }

                // Path 3: data.buybox_offer_id
                if (data.TryGetProperty("buybox_offer_id", out var buyboxOfferId))
                {
                    return buyboxOfferId.GetString();
                }
            }

            return null;
        }
        catch
        {
            return null;
        }
    }

    /// <summary>
    /// Calculates effective price including shipping cost.
    /// This is separate from BuyBoxOffer.EffectivePrice which doesn't include shipping.
    /// </summary>
    /// <param name="offer">The offer to calculate for.</param>
    /// <param name="shippingCost">Shipping cost to add (0 if unknown).</param>
    /// <returns>Effective price including shipping.</returns>
    public static decimal CalculateEffectivePriceWithShipping(BuyBoxOffer offer, decimal shippingCost = 0)
    {
        return offer.EffectivePrice + shippingCost;
    }
}
