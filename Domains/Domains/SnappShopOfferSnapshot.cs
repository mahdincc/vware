using Domains.SeedWork;
using System.ComponentModel.DataAnnotations;
using System.Diagnostics.CodeAnalysis;

namespace Domains;

public class SnappShopOfferSnapshot : Entity
{
    public SnappShopOfferSnapshot()
    {
        Shop = Enums.Shop.SnappShop;
    }

    // Identity / Run
    public Guid CrawlRunId { get; set; }
    public Guid? CalculatorRunId { get; set; }  // NEW: Optional reference to Calculator run
    public Enums.Shop Shop { get; set; }
    public string? VendorKey { get; set; }
    public DateTime CapturedAtUtc { get; set; } = DateTime.UtcNow;

    // Product identity
    public string? ProductUrl { get; set; }
    public string? SnappShopProductId { get; set; }
    public string? ParentProductId { get; set; }
    public long? ProductNumber { get; set; }
    public string? Sku { get; set; }
    public string? CategoryId { get; set; }
    public string? CategoryTitle { get; set; }
    public string? BrandTitleFa { get; set; }
    public string? BrandTitleEn { get; set; }
    public string? TitleFa { get; set; }
    public string? TitleEn { get; set; }

    // Variant identity
    public string? VariationId { get; set; }
    public string? AttributeValueId { get; set; }
    public string? ColorRaw { get; set; }
    public string? ColorNormalized { get; set; }  // NEW: Normalized color using ColorAliasDictionary
    public string? NormalizedVariantKey { get; set; }  // NEW: Canonical key = SnappShopProductId|ColorNormalized
    public string? WarrantyId { get; set; }
    public string? WarrantyTitle { get; set; }
    public string? WarrantyDuration { get; set; }
    public Guid? VWareProductVariantId { get; set; }

    // Seller / Offer identity
    public string? VendorId { get; set; }
    public string? VendorTitle { get; set; }
    public string? VendorHref { get; set; }
    public string? VendorProductInfoId { get; set; }

    // Price / Discount
    public decimal Price { get; set; }
    public decimal? SpecialPrice { get; set; }
    public int? SpecialPricePercentDiscount { get; set; }
    public string? SpecialPriceDiscountType { get; set; }
    public string? PriceUnit { get; set; }

    // Stock / Availability / Rating
    public int? Stock { get; set; }
    public bool? IsAvailableInShop { get; set; }
    public bool? IsAvailableInVendorInventory { get; set; }
    public bool? ShowRemainingStock { get; set; }
    public string? VendorRate { get; set; }
    public string? ProductAvailabilityMeta { get; set; }

    // NEW: Product-level attributes (parsed from SnappShop API)
    public decimal? ProductRating { get; set; }
    public int? ProductReviewCount { get; set; }
    public string? FeaturePackJson { get; set; }
    public string? AttributesJson { get; set; }

    // Shipping flags
    public bool? ShipNormalEnabled { get; set; }
    public bool? ShipAsapEnabled { get; set; }
    public bool? ShipBySellerEnabled { get; set; }
    public bool? HeavyEnabled { get; set; }
    public bool? HeavyShipBySellerEnabled { get; set; }
    public string? DeliveryTypeText { get; set; }

    // Buybox / ordering
    public bool IsInBox { get; set; }
    public int? SellerRank { get; set; }

    // Raw payload
    public string? RawJson { get; set; }
    public string? RawDomText { get; set; }

    // NEW: Competitor data (all sellers on this variant, serialized as JSON)
    public string? CompetitorsJson { get; set; }
    public int? CompetitorCount { get; set; }

    // NEW: Derived BuyBox (computed from CompetitorsJson)
    public decimal? BuyBoxPrice { get; set; }
    public string? BuyBoxSellerName { get; set; }
    public Enums.BuyBoxDerivationMode BuyBoxDerivationMode { get; set; }

    // NEW: Best supplier from SupplierOfferPrices
    public string? BestSupplierName { get; set; }
    public decimal? BestSupplierPrice { get; set; }
    public Enums.Shop? BestSupplierShop { get; set; }

    // NEW: VWare's calculated price and update status
    public decimal? CalculatedPrice { get; set; }
    public string? PricingMethodUsed { get; set; }  // WinBuyBox, WinAdi, WinbSarfe, WinExpress, Markup, etc.
    public bool UpdateApplied { get; set; }
    public string? SkipReason { get; set; }  // MinProfitViolation, ApiFailure, NoStock, etc.

    // NEW: Win flags (calculated by WinCalculator)
    public bool? WinBuyBox { get; set; }
    public bool? WinAdi { get; set; }
    public bool? WinbSarfe { get; set; }
    public bool? WinExpress { get; set; }

    // NEW: Win calculation metadata
    public string? WinBuyBoxReason { get; set; }  // e.g., "NoCompetitors", "MinProfitViolation"
    public string? WinAdiReason { get; set; }
    public string? WinbSarfeReason { get; set; }
    public string? WinExpressReason { get; set; }

    // Navigation
    public virtual CrawlerRun? CrawlerRun { get; set; }
    public virtual CalculatorRun? CalculatorRun { get; set; }  // NEW: Calculator run reference
    public virtual VWareProductVariant? VWareProductVariant { get; set; }
}
