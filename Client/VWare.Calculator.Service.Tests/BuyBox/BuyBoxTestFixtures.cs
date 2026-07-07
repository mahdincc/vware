using VWare.Calculator.Service.Infrastructure.BuyBox;

namespace VWare.Calculator.Service.Tests.BuyBox;

/// <summary>
/// Factory class for creating test fixtures and sample data for Buy Box tests.
/// Provides standardized test data that can be reused across different test cases.
/// </summary>
public static class BuyBoxTestFixtures
{
    #region Default Configuration Values

    /// <summary>
    /// Default configuration for tests.
    /// </summary>
    public static BuyBoxConfiguration DefaultConfig => new()
    {
        MinimumProfitPercentage = 7m,
        MaximumProfitPercentage = 7m,
        CommissionRate = 2.15m,
        InfrastructureFeeRate = 0.25m,
        DeliveryCost = 150_000m,
        UndercutAmount = 5_000m,
        RoundPriceUnit = 1_000m,
        VWareVendorId = "vware-001",
        VWareVendorNames = new List<string> { "کوییک سل", "quicksell", "vware" }
    };

    /// <summary>
    /// Configuration with mobile category rates (lower commission).
    /// </summary>
    public static BuyBoxConfiguration MobileCategoryConfig => new()
    {
        MinimumProfitPercentage = 7m,
        MaximumProfitPercentage = 7m,
        CommissionRate = 2.00m,
        InfrastructureFeeRate = 0.15m,
        DeliveryCost = 150_000m,
        UndercutAmount = 5_000m,
        RoundPriceUnit = 1_000m,
        VWareVendorId = "vware-001",
        VWareVendorNames = new List<string> { "کوییک سل", "quicksell", "vware" }
    };

    /// <summary>
    /// Configuration with higher commission rate (accessories).
    /// </summary>
    public static BuyBoxConfiguration AccessoriesCategoryConfig => new()
    {
        MinimumProfitPercentage = 7m,
        MaximumProfitPercentage = 7m,
        CommissionRate = 4.00m,
        InfrastructureFeeRate = 0.15m,
        DeliveryCost = 150_000m,
        UndercutAmount = 5_000m,
        RoundPriceUnit = 1_000m,
        VWareVendorId = "vware-001",
        VWareVendorNames = new List<string> { "کوییک سل", "quicksell", "vware" }
    };

    /// <summary>
    /// Configuration with no rounding.
    /// </summary>
    public static BuyBoxConfiguration NoRoundingConfig => new()
    {
        MinimumProfitPercentage = 7m,
        MaximumProfitPercentage = 7m,
        CommissionRate = 2.15m,
        InfrastructureFeeRate = 0.25m,
        DeliveryCost = 150_000m,
        UndercutAmount = 5_000m,
        RoundPriceUnit = 0m,
        VWareVendorId = "vware-001",
        VWareVendorNames = new List<string> { "کوییک سل", "quicksell", "vware" }
    };

    #endregion

    #region Sample Offers Factory

    /// <summary>
    /// Creates a basic competitor offer with standard attributes.
    /// </summary>
    public static BuyBoxOffer CreateCompetitorOffer(
        string vendorId = "competitor-001",
        string vendorName = "Competitor Store",
        decimal price = 1_000_000m,
        decimal? specialPrice = null,
        int stock = 10,
        string? vendorRate = "good",
        bool hasExpressShipping = false,
        bool hasStandardShipping = true,
        bool hasFbmShipping = false,
        string? colorName = "مشکی",
        string? colorValueId = "color-001",
        string? variationId = "var-001",
        string? warrantyId = "warranty-001",
        string? warrantyName = "گارانتی 18 ماهه",
        int? warrantyMonths = 18)
    {
        return new BuyBoxOffer
        {
            VendorProductInfoId = $"vpi-{vendorId}",
            VendorId = vendorId,
            VendorName = vendorName,
            Price = price,
            SpecialPrice = specialPrice,
            Stock = stock,
            VendorRate = vendorRate,
            HasExpressShipping = hasExpressShipping,
            HasStandardShipping = hasStandardShipping,
            HasFbmShipping = hasFbmShipping,
            IsVWare = false,
            ColorName = colorName,
            ColorValueId = colorValueId,
            VariationId = variationId,
            WarrantyId = warrantyId,
            WarrantyName = warrantyName,
            WarrantyMonths = warrantyMonths
        };
    }

    /// <summary>
    /// Creates a VWare offer.
    /// </summary>
    public static BuyBoxOffer CreateVWareOffer(
        decimal price = 1_100_000m,
        decimal? specialPrice = null,
        int stock = 10,
        string? vendorRate = "excellent",
        bool hasExpressShipping = true,
        bool hasStandardShipping = true,
        bool hasFbmShipping = true,
        string? colorName = "مشکی",
        string? colorValueId = "color-001",
        string? variationId = "var-001")
    {
        return new BuyBoxOffer
        {
            VendorProductInfoId = "vpi-vware-001",
            VendorId = "vware-001",
            VendorName = "کوییک سل",
            Price = price,
            SpecialPrice = specialPrice,
            Stock = stock,
            VendorRate = vendorRate,
            HasExpressShipping = hasExpressShipping,
            HasStandardShipping = hasStandardShipping,
            HasFbmShipping = hasFbmShipping,
            IsVWare = true,
            ColorName = colorName,
            ColorValueId = colorValueId,
            VariationId = variationId,
            WarrantyId = "warranty-vware",
            WarrantyName = "گارانتی 18 ماهه ویراوین",
            WarrantyMonths = 18
        };
    }

    /// <summary>
    /// Creates a list of competitor offers with varying prices.
    /// </summary>
    public static List<BuyBoxOffer> CreateCompetitorOffersWithPrices(params decimal[] prices)
    {
        return prices.Select((price, index) => CreateCompetitorOffer(
            vendorId: $"competitor-{index + 1:D3}",
            vendorName: $"Competitor {index + 1}",
            price: price
        )).ToList();
    }

    /// <summary>
    /// Creates a scenario with VWare as the lowest price (BuyBox winner).
    /// </summary>
    public static List<BuyBoxOffer> CreateScenarioVWareWinning()
    {
        return new List<BuyBoxOffer>
        {
            CreateVWareOffer(price: 950_000m),
            CreateCompetitorOffer(vendorId: "comp-001", vendorName: "Competitor A", price: 1_000_000m),
            CreateCompetitorOffer(vendorId: "comp-002", vendorName: "Competitor B", price: 1_050_000m),
            CreateCompetitorOffer(vendorId: "comp-003", vendorName: "Competitor C", price: 1_100_000m)
        };
    }

    /// <summary>
    /// Creates a scenario where VWare can win by undercutting.
    /// </summary>
    public static List<BuyBoxOffer> CreateScenarioVWareCanWin(decimal buyBoxPrice = 1_200_000m)
    {
        return new List<BuyBoxOffer>
        {
            CreateVWareOffer(price: 1_250_000m),
            CreateCompetitorOffer(vendorId: "comp-001", vendorName: "Competitor A (BuyBox)", price: buyBoxPrice),
            CreateCompetitorOffer(vendorId: "comp-002", vendorName: "Competitor B", price: 1_300_000m),
            CreateCompetitorOffer(vendorId: "comp-003", vendorName: "Competitor C", price: 1_400_000m)
        };
    }

    /// <summary>
    /// Creates a scenario where VWare cannot win without violating profit margin.
    /// </summary>
    public static List<BuyBoxOffer> CreateScenarioCannotWin(decimal buyBoxPrice = 900_000m)
    {
        return new List<BuyBoxOffer>
        {
            CreateVWareOffer(price: 1_100_000m),
            CreateCompetitorOffer(vendorId: "comp-001", vendorName: "Competitor A (BuyBox)", price: buyBoxPrice),
            CreateCompetitorOffer(vendorId: "comp-002", vendorName: "Competitor B", price: 950_000m),
            CreateCompetitorOffer(vendorId: "comp-003", vendorName: "Competitor C", price: 1_000_000m)
        };
    }

    /// <summary>
    /// Creates a scenario with all competitors out of stock.
    /// </summary>
    public static List<BuyBoxOffer> CreateScenarioAllCompetitorsOutOfStock()
    {
        return new List<BuyBoxOffer>
        {
            CreateVWareOffer(price: 1_100_000m, stock: 10),
            CreateCompetitorOffer(vendorId: "comp-001", price: 900_000m, stock: 0),
            CreateCompetitorOffer(vendorId: "comp-002", price: 950_000m, stock: 0),
            CreateCompetitorOffer(vendorId: "comp-003", price: 1_000_000m, stock: 0)
        };
    }

    /// <summary>
    /// Creates a scenario with multiple colors.
    /// </summary>
    public static List<BuyBoxOffer> CreateScenarioMultipleColors()
    {
        return new List<BuyBoxOffer>
        {
            // Black color
            CreateVWareOffer(price: 1_100_000m, colorName: "مشکی", colorValueId: "black-001"),
            CreateCompetitorOffer(vendorId: "comp-001", price: 1_000_000m, colorName: "مشکی", colorValueId: "black-001"),
            // Blue color
            CreateVWareOffer(price: 1_150_000m, colorName: "آبی", colorValueId: "blue-001"),
            CreateCompetitorOffer(vendorId: "comp-002", price: 1_050_000m, colorName: "آبی", colorValueId: "blue-001"),
            // White color
            CreateCompetitorOffer(vendorId: "comp-003", price: 1_200_000m, colorName: "سفید", colorValueId: "white-001")
        };
    }

    /// <summary>
    /// Creates a scenario with tie-breaker needed (same price, different shipping/rating).
    /// </summary>
    public static List<BuyBoxOffer> CreateScenarioTieBreaker()
    {
        return new List<BuyBoxOffer>
        {
            CreateCompetitorOffer(
                vendorId: "comp-001",
                vendorName: "Standard Seller",
                price: 1_000_000m,
                vendorRate: "good",
                hasExpressShipping: false,
                hasStandardShipping: true),
            CreateCompetitorOffer(
                vendorId: "comp-002",
                vendorName: "Express Seller",
                price: 1_000_000m,
                vendorRate: "good",
                hasExpressShipping: true,
                hasStandardShipping: true),
            CreateCompetitorOffer(
                vendorId: "comp-003",
                vendorName: "Excellent Rated Seller",
                price: 1_000_000m,
                vendorRate: "excellent",
                hasExpressShipping: false,
                hasStandardShipping: true),
            CreateVWareOffer(price: 1_050_000m)
        };
    }

    /// <summary>
    /// Creates a scenario with different shipping types.
    /// </summary>
    public static List<BuyBoxOffer> CreateScenarioDifferentShipping()
    {
        return new List<BuyBoxOffer>
        {
            CreateCompetitorOffer(
                vendorId: "express-001",
                vendorName: "Express Only Seller",
                price: 1_200_000m,
                hasExpressShipping: true,
                hasStandardShipping: false,
                hasFbmShipping: false),
            CreateCompetitorOffer(
                vendorId: "fbm-001",
                vendorName: "FBM Seller",
                price: 1_100_000m,
                hasExpressShipping: false,
                hasStandardShipping: true,
                hasFbmShipping: true),
            CreateCompetitorOffer(
                vendorId: "standard-001",
                vendorName: "Standard Only Seller",
                price: 1_000_000m,
                hasExpressShipping: false,
                hasStandardShipping: true,
                hasFbmShipping: false),
            CreateVWareOffer(
                price: 1_050_000m,
                hasExpressShipping: true,
                hasStandardShipping: true,
                hasFbmShipping: true)
        };
    }

    /// <summary>
    /// Creates a scenario with different warranty periods.
    /// </summary>
    public static List<BuyBoxOffer> CreateScenarioDifferentWarranties()
    {
        return new List<BuyBoxOffer>
        {
            CreateCompetitorOffer(
                vendorId: "warranty-6",
                vendorName: "6 Month Warranty",
                price: 900_000m,
                warrantyId: "w-6",
                warrantyName: "گارانتی 6 ماهه",
                warrantyMonths: 6),
            CreateCompetitorOffer(
                vendorId: "warranty-12",
                vendorName: "12 Month Warranty",
                price: 1_000_000m,
                warrantyId: "w-12",
                warrantyName: "گارانتی 12 ماهه",
                warrantyMonths: 12),
            CreateCompetitorOffer(
                vendorId: "warranty-18",
                vendorName: "18 Month Warranty",
                price: 1_100_000m,
                warrantyId: "w-18",
                warrantyName: "گارانتی 18 ماهه",
                warrantyMonths: 18),
            CreateVWareOffer(
                price: 1_150_000m)
        };
    }

    #endregion

    #region Pricing Test Values

    /// <summary>
    /// Common purchase costs for testing pricing formulas.
    /// </summary>
    public static class PurchaseCosts
    {
        public const decimal Low = 100_000m;        // 100K Toman
        public const decimal Medium = 500_000m;     // 500K Toman
        public const decimal High = 1_000_000m;     // 1M Toman
        public const decimal VeryHigh = 5_000_000m; // 5M Toman
        public const decimal Mobile = 10_000_000m;  // 10M Toman (typical mobile price)
    }

    /// <summary>
    /// Expected minimum profit prices calculated using default config.
    /// Formula: MinPrice = (Cost * 1.07 + 150000) / (1 - 0.024)
    /// </summary>
    public static class ExpectedMinPrices
    {
        // For 100,000 cost: (100000 * 1.07 + 150000) / 0.976 = 263,319.67 → 263,000 (rounded)
        public const decimal ForLowCost = 263_000m;

        // For 500,000 cost: (500000 * 1.07 + 150000) / 0.976 = 701,639.34 → 701,000 (rounded)
        public const decimal ForMediumCost = 701_000m;

        // For 1,000,000 cost: (1000000 * 1.07 + 150000) / 0.976 = 1,249,180.33 → 1,249,000 (rounded)
        public const decimal ForHighCost = 1_249_000m;
    }

    #endregion

    #region Filter Fixtures

    /// <summary>
    /// Filter for black color only.
    /// </summary>
    public static BuyBoxFilter BlackColorFilter => new()
    {
        ColorName = "مشکی",
        RequireInStock = true
    };

    /// <summary>
    /// Filter for express shipping only.
    /// </summary>
    public static BuyBoxFilter ExpressShippingFilter => new()
    {
        ShippingType = "express",
        RequireInStock = true
    };

    /// <summary>
    /// Filter for minimum 12 months warranty.
    /// </summary>
    public static BuyBoxFilter MinWarrantyFilter => new()
    {
        MinWarrantyMonths = 12,
        RequireInStock = true
    };

    /// <summary>
    /// Filter for excellent vendor rating.
    /// </summary>
    public static BuyBoxFilter ExcellentRatingFilter => new()
    {
        MinVendorRate = "excellent",
        RequireInStock = true
    };

    /// <summary>
    /// Filter excluding VWare offers.
    /// </summary>
    public static BuyBoxFilter ExcludeVWareFilter => new()
    {
        ExcludeVWare = true,
        RequireInStock = true
    };

    #endregion
}
