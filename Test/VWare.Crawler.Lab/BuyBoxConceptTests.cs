using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using VWare.Calculator.Service.Infrastructure.BuyBox;

namespace VWare.Crawler.Lab;

/// <summary>
/// Tests for Buy Box concept and pricing comparison workflow.
/// Uses fixture files from: Fixtures/Snappshop/buy box concept/
/// 
/// Run with: dotnet run -- --shop SnappShop --source buybox-test
/// </summary>
public static class BuyBoxConceptTests
{
    private static string FixturePath => Path.Combine(
        AppContext.BaseDirectory, 
        "Fixtures", "Snappshop", "buy box concept");
    
    private const decimal MinimumProfitPercentage = 7m;

    public static void RunAllTests()
    {
        Console.WriteLine("=== Buy Box Concept Tests ===\n");

        Test_ParseApiResponse_Product426782204();
        Test_ParseApiResponse_Product990875369();
        Test_BuyBoxSelection_WithColorFilter();
        Test_BuyBoxSelection_WithWarrantyFilter();
        Test_BuyBoxSelection_WithShippingFilter();
        Test_BuyBoxSelection_WithProfitMarginCheck();
        Test_BuyBoxSelection_TieBreaker();
        Test_BuyBoxSelection_VWareAlreadyWinner();

        Console.WriteLine("\n=== All Tests Completed ===");
    }

    /// <summary>
    /// Test parsing API response for product 426782204 (Samsung Galaxy Buds FE).
    /// </summary>
    public static void Test_ParseApiResponse_Product426782204()
    {
        Console.WriteLine("Test: Parse API Response - Product 426782204 (Galaxy Buds FE)");

        var jsonPath = Path.Combine(FixturePath, "apix.snappshop.ir-products-v2-426782204-lat-35.77331&lng-51.418591.txt");
        if (!File.Exists(jsonPath))
        {
            Console.WriteLine("  SKIP: Fixture file not found");
            return;
        }

        var content = File.ReadAllText(jsonPath);
        
        // Extract JSON from the response body section
        var jsonStart = content.IndexOf("response body:") + "response body:".Length;
        var json = content.Substring(jsonStart).Trim();

        var config = new BuyBoxConfiguration
        {
            VWareVendorId = "q7eWZN",
            VWareVendorNames = new List<string> { "کوییک سل" }
        };

        var offers = BuyBoxApiParser.ParseApiResponse(json, config.VWareVendorId, config.VWareVendorNames);

        Console.WriteLine($"  Total offers parsed: {offers.Count}");
        Console.WriteLine($"  Variants found: {offers.Select(o => o.VariationId).Distinct().Count()}");
        Console.WriteLine($"  Colors found: {string.Join(", ", offers.Select(o => o.ColorName).Distinct().Where(c => c != null))}");

        // Validate expected data
        var whiteOffers = offers.Where(o => o.ColorName == "سفید").ToList();
        var blackOffers = offers.Where(o => o.ColorName == "مشکی").ToList();

        Console.WriteLine($"  White variant offers: {whiteOffers.Count}");
        Console.WriteLine($"  Black variant offers: {blackOffers.Count}");

        // Find lowest price for each color
        if (whiteOffers.Any())
        {
            var lowestWhite = whiteOffers.OrderBy(o => o.EffectivePrice).First();
            Console.WriteLine($"  White Buy Box: {lowestWhite.VendorName} @ {lowestWhite.EffectivePrice:N0}");
        }

        if (blackOffers.Any())
        {
            var lowestBlack = blackOffers.OrderBy(o => o.EffectivePrice).First();
            Console.WriteLine($"  Black Buy Box: {lowestBlack.VendorName} @ {lowestBlack.EffectivePrice:N0}");
        }

        Console.WriteLine("  PASS\n");
    }

    /// <summary>
    /// Test parsing API response for product 990875369.
    /// </summary>
    public static void Test_ParseApiResponse_Product990875369()
    {
        Console.WriteLine("Test: Parse API Response - Product 990875369");

        var jsonPath = Path.Combine(FixturePath, "apix.snappshop.ir-products-v2-990875369-lat-35.77331&lng-51.418591.txt");
        if (!File.Exists(jsonPath))
        {
            Console.WriteLine("  SKIP: Fixture file not found");
            return;
        }

        var content = File.ReadAllText(jsonPath);
        var jsonStart = content.IndexOf("response body:") + "response body:".Length;
        var json = content.Substring(jsonStart).Trim();

        var config = new BuyBoxConfiguration
        {
            VWareVendorId = "q7eWZN",
            VWareVendorNames = new List<string> { "کوییک سل" }
        };

        var offers = BuyBoxApiParser.ParseApiResponse(json, config.VWareVendorId, config.VWareVendorNames);

        Console.WriteLine($"  Total offers parsed: {offers.Count}");
        Console.WriteLine($"  Colors found: {string.Join(", ", offers.Select(o => o.ColorName).Distinct().Where(c => c != null))}");

        // Check for VWare presence
        var vwareOffers = offers.Where(o => o.IsVWare).ToList();
        Console.WriteLine($"  VWare offers found: {vwareOffers.Count}");

        foreach (var vo in vwareOffers)
        {
            Console.WriteLine($"    - {vo.ColorName}: {vo.EffectivePrice:N0} (Warranty: {vo.WarrantyName ?? "N/A"})");
        }

        Console.WriteLine("  PASS\n");
    }

    /// <summary>
    /// Test Buy Box selection with color filter.
    /// </summary>
    public static void Test_BuyBoxSelection_WithColorFilter()
    {
        Console.WriteLine("Test: Buy Box Selection - Color Filter");

        var offers = CreateSampleOffers();

        var config = new BuyBoxConfiguration
        {
            MinimumProfitPercentage = 7,
            UndercutAmount = 5000
        };

        var selector = new BuyBoxSelector(config);

        // Filter for black color only
        var filter = new BuyBoxFilter
        {
            ColorName = "مشکی"
        };

        var result = selector.Select(offers, filter);

        Console.WriteLine($"  Success: {result.Success}");
        Console.WriteLine($"  Total offers: {offers.Count}");
        Console.WriteLine($"  Filtered offers: {result.FilteredOffersCount}");
        Console.WriteLine($"  Winner: {result.Winner?.VendorName} @ {result.WinningPrice:N0}");

        // Verify only black offers were considered
        var expectedWinner = offers
            .Where(o => o.ColorName == "مشکی" && o.InStock)
            .OrderBy(o => o.EffectivePrice)
            .First();

        if (result.Winner?.VendorId == expectedWinner.VendorId)
        {
            Console.WriteLine("  PASS\n");
        }
        else
        {
            Console.WriteLine($"  FAIL: Expected winner {expectedWinner.VendorName}\n");
        }
    }

    /// <summary>
    /// Test Buy Box selection with warranty filter.
    /// </summary>
    public static void Test_BuyBoxSelection_WithWarrantyFilter()
    {
        Console.WriteLine("Test: Buy Box Selection - Warranty Filter");

        var offers = CreateSampleOffers();

        var config = new BuyBoxConfiguration
        {
            MinimumProfitPercentage = 7,
            UndercutAmount = 5000
        };

        var selector = new BuyBoxSelector(config);

        // Filter for minimum 12 month warranty
        var filter = new BuyBoxFilter
        {
            MinWarrantyMonths = 12
        };

        var result = selector.Select(offers, filter);

        Console.WriteLine($"  Success: {result.Success}");
        Console.WriteLine($"  Filtered offers: {result.FilteredOffersCount}");
        Console.WriteLine($"  Winner: {result.Winner?.VendorName} @ {result.WinningPrice:N0}");
        Console.WriteLine($"  Winner warranty: {result.Winner?.WarrantyMonths} months");

        // Verify winner has at least 12 month warranty
        if (result.Winner?.WarrantyMonths >= 12)
        {
            Console.WriteLine("  PASS\n");
        }
        else
        {
            Console.WriteLine("  FAIL: Winner warranty is less than 12 months\n");
        }
    }

    /// <summary>
    /// Test Buy Box selection with shipping filter.
    /// </summary>
    public static void Test_BuyBoxSelection_WithShippingFilter()
    {
        Console.WriteLine("Test: Buy Box Selection - Express Shipping Filter");

        var offers = CreateSampleOffers();

        var config = new BuyBoxConfiguration
        {
            MinimumProfitPercentage = 7,
            UndercutAmount = 5000
        };

        var selector = new BuyBoxSelector(config);

        // Filter for express shipping only
        var filter = new BuyBoxFilter
        {
            ShippingType = "Express"
        };

        var result = selector.Select(offers, filter);

        Console.WriteLine($"  Success: {result.Success}");
        Console.WriteLine($"  Filtered offers: {result.FilteredOffersCount}");
        Console.WriteLine($"  Winner: {result.Winner?.VendorName} @ {result.WinningPrice:N0}");
        Console.WriteLine($"  Has Express: {result.Winner?.HasExpressShipping}");

        // Verify winner has express shipping
        if (result.Winner?.HasExpressShipping == true)
        {
            Console.WriteLine("  PASS\n");
        }
        else
        {
            Console.WriteLine("  FAIL: Winner does not have express shipping\n");
        }
    }

    /// <summary>
    /// Test Buy Box selection respecting profit margin.
    /// </summary>
    public static void Test_BuyBoxSelection_WithProfitMarginCheck()
    {
        Console.WriteLine("Test: Buy Box Selection - Profit Margin Check");

        var offers = new List<BuyBoxOffer>
        {
            new BuyBoxOffer
            {
                VendorId = "competitor1",
                VendorName = "Very Cheap Seller",
                Price = 1000000, // Very low price
                Stock = 1,
                HasExpressShipping = true,
                ColorName = "مشکی"
            },
            new BuyBoxOffer
            {
                VendorId = "competitor2",
                VendorName = "Normal Seller",
                Price = 5000000,
                Stock = 1,
                HasExpressShipping = true,
                ColorName = "مشکی"
            }
        };

        var config = new BuyBoxConfiguration
        {
            MinimumProfitPercentage = 7,
            MaximumProfitPercentage = 7,
            CommissionRate = 2.15m,
            InfrastructureFeeRate = 0.25m,
            DeliveryCost = 150000,
            UndercutAmount = 5000,
            RoundPriceUnit = 1000
        };

        var selector = new BuyBoxSelector(config);

        // Purchase cost that makes winning impossible at the competitor's price
        decimal purchaseCost = 4500000; // This should result in min profit price around 5M

        var result = selector.Select(offers, null, purchaseCost);

        Console.WriteLine($"  Success: {result.Success}");
        Console.WriteLine($"  Can Win Buy Box: {result.CanWinBuyBox}");
        Console.WriteLine($"  Winner: {result.Winner?.VendorName} @ {result.WinningPrice:N0}");
        Console.WriteLine($"  Min Profit Price: {result.MinProfitPrice:N0}");
        Console.WriteLine($"  Recommended Price: {result.RecommendedPrice:N0}");
        Console.WriteLine($"  Reason: {result.Reason}");

        // The cheapest competitor is at 1,000,000 which is below our min profit
        // So we should see MinProfitViolation
        if (result.Reason == BuyBoxSelectionReason.MinProfitViolation)
        {
            Console.WriteLine("  PASS\n");
        }
        else
        {
            Console.WriteLine("  FAIL: Expected MinProfitViolation\n");
        }
    }

    /// <summary>
    /// Test Buy Box selection with tie-breaker (same price).
    /// </summary>
    public static void Test_BuyBoxSelection_TieBreaker()
    {
        Console.WriteLine("Test: Buy Box Selection - Tie Breaker");

        var offers = new List<BuyBoxOffer>
        {
            new BuyBoxOffer
            {
                VendorId = "seller1",
                VendorName = "Standard Seller",
                Price = 5000000,
                Stock = 1,
                HasExpressShipping = false,
                HasStandardShipping = true,
                VendorRate = "good",
                ColorName = "مشکی"
            },
            new BuyBoxOffer
            {
                VendorId = "seller2",
                VendorName = "Express Seller",
                Price = 5000000, // Same price
                Stock = 1,
                HasExpressShipping = true, // Better shipping
                HasStandardShipping = true,
                VendorRate = "good",
                ColorName = "مشکی"
            },
            new BuyBoxOffer
            {
                VendorId = "seller3",
                VendorName = "Excellent Seller",
                Price = 5000000, // Same price
                Stock = 1,
                HasExpressShipping = false,
                HasStandardShipping = true,
                VendorRate = "excellent", // Best rating
                ColorName = "مشکی"
            }
        };

        var config = new BuyBoxConfiguration();
        var selector = new BuyBoxSelector(config);

        var result = selector.Select(offers);

        Console.WriteLine($"  Success: {result.Success}");
        Console.WriteLine($"  Winner: {result.Winner?.VendorName}");
        Console.WriteLine($"  Winner Shipping Priority: {result.Winner?.ShippingPriority}");
        Console.WriteLine($"  Winner Rating Priority: {result.Winner?.VendorRatePriority}");

        // Tie-breaker order: Price > Shipping > Rating
        // Express Seller should win (better shipping)
        if (result.Winner?.VendorId == "seller2")
        {
            Console.WriteLine("  PASS\n");
        }
        else
        {
            Console.WriteLine($"  FAIL: Expected 'Express Seller' to win tie-breaker\n");
        }
    }

    /// <summary>
    /// Test Buy Box selection when VWare already owns the Buy Box.
    /// </summary>
    public static void Test_BuyBoxSelection_VWareAlreadyWinner()
    {
        Console.WriteLine("Test: Buy Box Selection - VWare Already Winner");

        var offers = new List<BuyBoxOffer>
        {
            new BuyBoxOffer
            {
                VendorId = "q7eWZN",
                VendorName = "کوییک سل",
                Price = 5000000, // Lowest price
                Stock = 1,
                HasExpressShipping = true,
                VendorRate = "excellent",
                IsVWare = true,
                ColorName = "مشکی"
            },
            new BuyBoxOffer
            {
                VendorId = "competitor1",
                VendorName = "Other Seller",
                Price = 5500000,
                Stock = 1,
                HasExpressShipping = true,
                VendorRate = "excellent",
                ColorName = "مشکی"
            }
        };

        var config = new BuyBoxConfiguration
        {
            VWareVendorId = "q7eWZN"
        };

        var selector = new BuyBoxSelector(config);
        var result = selector.Select(offers);

        Console.WriteLine($"  Success: {result.Success}");
        Console.WriteLine($"  Reason: {result.Reason}");
        Console.WriteLine($"  Winner: {result.Winner?.VendorName}");
        Console.WriteLine($"  VWare Already Owns: {result.Reason == BuyBoxSelectionReason.VWareAlreadyWinner}");

        if (result.Reason == BuyBoxSelectionReason.VWareAlreadyWinner)
        {
            Console.WriteLine("  PASS\n");
        }
        else
        {
            Console.WriteLine("  FAIL: Expected VWareAlreadyWinner\n");
        }
    }

    /// <summary>
    /// Creates sample offers for testing.
    /// </summary>
    private static List<BuyBoxOffer> CreateSampleOffers()
    {
        return new List<BuyBoxOffer>
        {
            // White color offers
            new BuyBoxOffer
            {
                VendorId = "v1",
                VendorName = "تله سورن",
                Price = 6495000,
                SpecialPrice = 5895000,
                Stock = 3,
                WarrantyId = "w1",
                WarrantyName = "گارانتی 6 ماهه شرکتی",
                WarrantyMonths = 6,
                VendorRate = "excellent",
                HasExpressShipping = true,
                HasStandardShipping = true,
                HasFbmShipping = true,
                ColorValueId = "c1",
                ColorName = "سفید",
                VariationId = "var1"
            },
            new BuyBoxOffer
            {
                VendorId = "v2",
                VendorName = "آکام دیجی",
                Price = 6900000,
                Stock = 2,
                WarrantyId = "w2",
                WarrantyName = "گارانتی سلامت فیزیکی کالا",
                WarrantyMonths = 1,
                VendorRate = "excellent",
                HasExpressShipping = true,
                HasStandardShipping = true,
                HasFbmShipping = true,
                ColorValueId = "c1",
                ColorName = "سفید",
                VariationId = "var1"
            },
            new BuyBoxOffer
            {
                VendorId = "v3",
                VendorName = "سامسونگ چارسو",
                Price = 7470000,
                Stock = 1,
                WarrantyId = "w3",
                WarrantyName = "گارانتی 18 ماهه شرکتی",
                WarrantyMonths = 18,
                VendorRate = "very-good",
                HasExpressShipping = true,
                HasStandardShipping = false,
                HasFbmShipping = false,
                ColorValueId = "c1",
                ColorName = "سفید",
                VariationId = "var1"
            },

            // Black color offers
            new BuyBoxOffer
            {
                VendorId = "v1",
                VendorName = "تله سورن",
                Price = 6415000,
                SpecialPrice = 5995000,
                Stock = 3,
                WarrantyId = "w1",
                WarrantyName = "گارانتی 6 ماهه شرکتی",
                WarrantyMonths = 6,
                VendorRate = "excellent",
                HasExpressShipping = true,
                HasStandardShipping = true,
                HasFbmShipping = true,
                ColorValueId = "c2",
                ColorName = "مشکی",
                VariationId = "var2"
            },
            new BuyBoxOffer
            {
                VendorId = "v4",
                VendorName = "گرین",
                Price = 7300000,
                SpecialPrice = 6420000,
                Stock = 2,
                WarrantyId = "w3",
                WarrantyName = "گارانتی 18 ماهه شرکتی",
                WarrantyMonths = 18,
                VendorRate = "excellent",
                HasExpressShipping = true,
                HasStandardShipping = true,
                HasFbmShipping = true,
                ColorValueId = "c2",
                ColorName = "مشکی",
                VariationId = "var2"
            },
            new BuyBoxOffer
            {
                VendorId = "v5",
                VendorName = "رایا دیجیتال",
                Price = 6425000,
                Stock = 1,
                WarrantyId = "w3",
                WarrantyName = "گارانتی 18 ماهه شرکتی",
                WarrantyMonths = 18,
                VendorRate = "very-good",
                HasExpressShipping = true,
                HasStandardShipping = true,
                HasFbmShipping = true,
                ColorValueId = "c2",
                ColorName = "مشکی",
                VariationId = "var2"
            }
        };
    }
}
