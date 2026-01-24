using FluentAssertions;
using VWare.Calculator.Service.Infrastructure.BuyBox;
using Xunit;
using Xunit.Abstractions;

namespace VWare.Calculator.Service.Tests.BuyBox;

/// <summary>
/// QA Test Runner for BuyBox system validation.
/// Provides comprehensive test coverage with detailed reporting.
/// Run this test class to validate the entire BuyBox system.
/// </summary>
public class BuyBoxQaTestRunner
{
    private readonly ITestOutputHelper _output;
    private readonly BuyBoxSelector _selector;
    private readonly BuyBoxPricingService _service;
    private readonly BuyBoxConfiguration _config;

    public BuyBoxQaTestRunner(ITestOutputHelper output)
    {
        _output = output;
        _config = BuyBoxTestFixtures.DefaultConfig;
        _selector = new BuyBoxSelector(_config);
        _service = new BuyBoxPricingService(_config);
    }

    #region QA Checklist Runner

    [Fact]
    public void RunFullQaChecklist()
    {
        _output.WriteLine("========================================");
        _output.WriteLine("BuyBox System QA Checklist");
        _output.WriteLine("========================================\n");

        var results = new List<QaTestResult>();

        // Functional Tests
        results.Add(RunTest("QA-001", "MinPrice calculation with standard values", QA001_MinPriceCalculation));
        results.Add(RunTest("QA-002", "MinPrice with category-specific commission", QA002_CategoryCommission));
        results.Add(RunTest("QA-003", "BuyBox winner detection (lowest price)", QA003_WinnerDetection));
        results.Add(RunTest("QA-006", "VWare offer identification by ID", QA006_VWareIdentification));
        results.Add(RunTest("QA-007", "VWare offer identification by name", QA007_VWareNameMatch));
        results.Add(RunTest("QA-008", "Recommended price > MinPrice check", QA008_RecommendedAboveMin));
        results.Add(RunTest("QA-009", "Undercut calculation (5000 Toman)", QA009_UndercutCalculation));
        results.Add(RunTest("QA-010", "Price rounding to 1000 unit", QA010_PriceRounding));

        // Edge Case Tests
        results.Add(RunTest("QA-011", "No competitors in stock", QA011_NoCompetitorsInStock));
        results.Add(RunTest("QA-012", "All competitors cheaper than MinPrice", QA012_AllCheaperThanMin));
        results.Add(RunTest("QA-013", "VWare is current BuyBox winner", QA013_VWareAlreadyWinner));
        results.Add(RunTest("QA-014", "Multiple offers same price (tie-breaker)", QA014_TieBreaker));
        results.Add(RunTest("QA-015", "Missing color variant", QA015_MissingColor));
        results.Add(RunTest("QA-016", "Zero purchase cost", QA016_ZeroCost));
        results.Add(RunTest("QA-017", "Negative purchase cost", QA017_NegativeCost));
        results.Add(RunTest("QA-018", "Commission rate >= 100%", QA018_InvalidCommission));

        // Regression Scenarios
        results.Add(RunTest("REG-001", "Standard BuyBox Win scenario", REG001_StandardWin));
        results.Add(RunTest("REG-002", "Cannot Win BuyBox scenario", REG002_CannotWin));
        results.Add(RunTest("REG-003", "VWare Already Winner scenario", REG003_VWareWinner));
        results.Add(RunTest("REG-004", "No Competition scenario", REG004_NoCompetition));
        results.Add(RunTest("REG-005", "Category Mobile (2% commission)", REG005_MobileCategory));

        // Print Summary
        PrintSummary(results);
    }

    #endregion

    #region Individual QA Tests

    private bool QA001_MinPriceCalculation()
    {
        var purchaseCost = 100_000m;
        var minPrice = _service.CalculateMinProfitPrice(purchaseCost);
        _output.WriteLine($"  Purchase Cost: {purchaseCost:N0}");
        _output.WriteLine($"  Calculated MinPrice: {minPrice:N0}");
        _output.WriteLine($"  Expected: 263,000");
        return minPrice == 263_000m;
    }

    private bool QA002_CategoryCommission()
    {
        var purchaseCost = 100_000m;
        var mobileService = new BuyBoxPricingService(BuyBoxTestFixtures.MobileCategoryConfig);
        var standardMinPrice = _service.CalculateMinProfitPrice(purchaseCost);
        var mobileMinPrice = mobileService.CalculateMinProfitPrice(purchaseCost);
        _output.WriteLine($"  Standard MinPrice: {standardMinPrice:N0}");
        _output.WriteLine($"  Mobile MinPrice: {mobileMinPrice:N0}");
        return mobileMinPrice < standardMinPrice;
    }

    private bool QA003_WinnerDetection()
    {
        var offers = BuyBoxTestFixtures.CreateCompetitorOffersWithPrices(1_200_000m, 1_000_000m, 1_500_000m);
        var result = _selector.Select(offers);
        _output.WriteLine($"  Winner Price: {result.Winner?.Price:N0}");
        _output.WriteLine($"  Expected: 1,000,000");
        return result.Winner?.Price == 1_000_000m;
    }

    private bool QA006_VWareIdentification()
    {
        var offers = BuyBoxTestFixtures.CreateScenarioVWareWinning();
        var result = _selector.Select(offers);
        _output.WriteLine($"  VWare Offer Found: {result.VWareOffer != null}");
        _output.WriteLine($"  Is VWare: {result.VWareOffer?.IsVWare}");
        return result.VWareOffer != null && result.VWareOffer.IsVWare;
    }

    private bool QA007_VWareNameMatch()
    {
        var offer = new BuyBoxOffer
        {
            VendorName = "کوییک سل",
            Price = 1_000_000m,
            Stock = 10
        };
        // VWare name should be in the config's VWareVendorNames
        var isMatch = _config.VWareVendorNames.Any(n =>
            offer.VendorName.Contains(n, StringComparison.OrdinalIgnoreCase));
        _output.WriteLine($"  Vendor Name: {offer.VendorName}");
        _output.WriteLine($"  Is VWare Match: {isMatch}");
        return isMatch;
    }

    private bool QA008_RecommendedAboveMin()
    {
        var purchaseCost = 1_000_000m;
        var offers = BuyBoxTestFixtures.CreateScenarioCannotWin(buyBoxPrice: 1_200_000m);
        var result = _selector.Select(offers, null, purchaseCost);
        _output.WriteLine($"  Recommended: {result.RecommendedPrice:N0}");
        _output.WriteLine($"  MinProfit: {result.MinProfitPrice:N0}");
        return result.RecommendedPrice >= result.MinProfitPrice;
    }

    private bool QA009_UndercutCalculation()
    {
        var buyBoxPrice = 500_000m;
        var recommended = _service.CalculateRecommendedPrice(buyBoxPrice);
        _output.WriteLine($"  BuyBox Price: {buyBoxPrice:N0}");
        _output.WriteLine($"  Recommended: {recommended:N0}");
        _output.WriteLine($"  Expected: 495,000 (undercut by 5,000)");
        return recommended == 495_000m;
    }

    private bool QA010_PriceRounding()
    {
        var purchaseCost = 123_456m;
        var minPrice = _service.CalculateMinProfitPrice(purchaseCost);
        var isRounded = minPrice % 1000 == 0;
        _output.WriteLine($"  Purchase Cost: {purchaseCost:N0}");
        _output.WriteLine($"  MinPrice: {minPrice:N0}");
        _output.WriteLine($"  Is Rounded to 1000: {isRounded}");
        return isRounded;
    }

    private bool QA011_NoCompetitorsInStock()
    {
        var offers = BuyBoxTestFixtures.CreateScenarioAllCompetitorsOutOfStock();
        var result = _selector.Select(offers);
        _output.WriteLine($"  Winner: {result.Winner?.VendorName}");
        _output.WriteLine($"  Is VWare: {result.Winner?.IsVWare}");
        _output.WriteLine($"  Matching Offers (in stock): {result.MatchingOffers.Count}");
        return result.Winner?.IsVWare == true && result.MatchingOffers.Count == 1;
    }

    private bool QA012_AllCheaperThanMin()
    {
        var purchaseCost = 1_000_000m;
        var offers = new List<BuyBoxOffer>
        {
            BuyBoxTestFixtures.CreateVWareOffer(price: 1_400_000m),
            BuyBoxTestFixtures.CreateCompetitorOffer(price: 1_100_000m),
            BuyBoxTestFixtures.CreateCompetitorOffer(vendorId: "c2", price: 1_150_000m)
        };
        var result = _selector.Select(offers, null, purchaseCost);
        _output.WriteLine($"  Reason: {result.Reason}");
        _output.WriteLine($"  CanWinBuyBox: {result.CanWinBuyBox}");
        return result.Reason == BuyBoxSelectionReason.MinProfitViolation && !result.CanWinBuyBox;
    }

    private bool QA013_VWareAlreadyWinner()
    {
        var offers = BuyBoxTestFixtures.CreateScenarioVWareWinning();
        var result = _selector.Select(offers);
        _output.WriteLine($"  Reason: {result.Reason}");
        _output.WriteLine($"  Winner Is VWare: {result.Winner?.IsVWare}");
        return result.Reason == BuyBoxSelectionReason.VWareAlreadyWinner;
    }

    private bool QA014_TieBreaker()
    {
        var offers = BuyBoxTestFixtures.CreateScenarioTieBreaker();
        var result = _selector.Select(offers);
        _output.WriteLine($"  Winner: {result.Winner?.VendorName}");
        _output.WriteLine($"  Has Express Shipping: {result.Winner?.HasExpressShipping}");
        return result.Winner?.HasExpressShipping == true;
    }

    private bool QA015_MissingColor()
    {
        var offers = new List<BuyBoxOffer>
        {
            BuyBoxTestFixtures.CreateCompetitorOffer(colorName: "مشکی")
        };
        var filter = new BuyBoxFilter { ColorName = "قرمز" }; // Non-existent
        var result = _selector.Select(offers, filter);
        _output.WriteLine($"  Reason: {result.Reason}");
        return result.Reason == BuyBoxSelectionReason.NoMatchingOffers;
    }

    private bool QA016_ZeroCost()
    {
        var minPrice = _service.CalculateMinProfitPrice(0m);
        _output.WriteLine($"  MinPrice for zero cost: {minPrice}");
        return minPrice == 0m;
    }

    private bool QA017_NegativeCost()
    {
        var minPrice = _service.CalculateMinProfitPrice(-50_000m);
        _output.WriteLine($"  MinPrice for negative cost: {minPrice}");
        return minPrice == 0m;
    }

    private bool QA018_InvalidCommission()
    {
        var invalidConfig = new BuyBoxConfiguration { CommissionRate = 100m };
        var invalidService = new BuyBoxPricingService(invalidConfig);
        var minPrice = invalidService.CalculateMinProfitPrice(100_000m);
        _output.WriteLine($"  MinPrice with 100% commission: {minPrice}");
        return minPrice == decimal.MaxValue;
    }

    #endregion

    #region Regression Scenarios

    private bool REG001_StandardWin()
    {
        var purchaseCost = 100_000m;
        var buyBoxPrice = 400_000m;
        var offers = new List<BuyBoxOffer>
        {
            BuyBoxTestFixtures.CreateVWareOffer(price: 450_000m),
            BuyBoxTestFixtures.CreateCompetitorOffer(price: buyBoxPrice)
        };
        var result = _selector.Select(offers, null, purchaseCost);

        _output.WriteLine($"  Purchase Cost: {purchaseCost:N0}");
        _output.WriteLine($"  BuyBox Price: {buyBoxPrice:N0}");
        _output.WriteLine($"  Recommended: {result.RecommendedPrice:N0}");
        _output.WriteLine($"  CanWin: {result.CanWinBuyBox}");
        _output.WriteLine($"  MinProfit: {result.MinProfitPrice:N0}");

        return result.CanWinBuyBox &&
               result.RecommendedPrice == 395_000m &&
               result.RecommendedPrice > result.MinProfitPrice;
    }

    private bool REG002_CannotWin()
    {
        var purchaseCost = 1_000_000m;
        var buyBoxPrice = 1_200_000m;
        var offers = new List<BuyBoxOffer>
        {
            BuyBoxTestFixtures.CreateVWareOffer(price: 1_400_000m),
            BuyBoxTestFixtures.CreateCompetitorOffer(price: buyBoxPrice)
        };
        var result = _selector.Select(offers, null, purchaseCost);

        _output.WriteLine($"  Purchase Cost: {purchaseCost:N0}");
        _output.WriteLine($"  BuyBox Price: {buyBoxPrice:N0}");
        _output.WriteLine($"  MinProfit: {result.MinProfitPrice:N0}");
        _output.WriteLine($"  CanWin: {result.CanWinBuyBox}");
        _output.WriteLine($"  Reason: {result.Reason}");

        return !result.CanWinBuyBox &&
               result.Reason == BuyBoxSelectionReason.MinProfitViolation;
    }

    private bool REG003_VWareWinner()
    {
        var offers = BuyBoxTestFixtures.CreateScenarioVWareWinning();
        var result = _selector.Select(offers);

        _output.WriteLine($"  Winner: {result.Winner?.VendorName}");
        _output.WriteLine($"  Is VWare: {result.Winner?.IsVWare}");
        _output.WriteLine($"  Reason: {result.Reason}");

        return result.Reason == BuyBoxSelectionReason.VWareAlreadyWinner;
    }

    private bool REG004_NoCompetition()
    {
        var offers = BuyBoxTestFixtures.CreateScenarioAllCompetitorsOutOfStock();
        var result = _selector.Select(offers);

        _output.WriteLine($"  Total Offers: {offers.Count}");
        _output.WriteLine($"  In Stock Offers: {result.MatchingOffers.Count}");
        _output.WriteLine($"  Winner: {result.Winner?.VendorName}");

        return result.Winner?.IsVWare == true;
    }

    private bool REG005_MobileCategory()
    {
        var purchaseCost = 10_000_000m;
        var standardService = new BuyBoxPricingService(BuyBoxTestFixtures.DefaultConfig);
        var mobileService = new BuyBoxPricingService(BuyBoxTestFixtures.MobileCategoryConfig);

        var standardMin = standardService.CalculateMinProfitPrice(purchaseCost);
        var mobileMin = mobileService.CalculateMinProfitPrice(purchaseCost);

        _output.WriteLine($"  Purchase Cost: {purchaseCost:N0}");
        _output.WriteLine($"  Standard MinPrice: {standardMin:N0}");
        _output.WriteLine($"  Mobile MinPrice: {mobileMin:N0}");
        _output.WriteLine($"  Difference: {standardMin - mobileMin:N0}");

        return mobileMin < standardMin;
    }

    #endregion

    #region Helper Methods

    private QaTestResult RunTest(string testId, string description, Func<bool> testFunc)
    {
        _output.WriteLine($"\n{testId}: {description}");
        _output.WriteLine(new string('-', 50));

        try
        {
            var passed = testFunc();
            var status = passed ? "PASSED" : "FAILED";
            _output.WriteLine($"  Status: {status}");
            return new QaTestResult(testId, description, passed, null);
        }
        catch (Exception ex)
        {
            _output.WriteLine($"  Status: ERROR - {ex.Message}");
            return new QaTestResult(testId, description, false, ex.Message);
        }
    }

    private void PrintSummary(List<QaTestResult> results)
    {
        _output.WriteLine("\n========================================");
        _output.WriteLine("QA CHECKLIST SUMMARY");
        _output.WriteLine("========================================");

        var passed = results.Count(r => r.Passed);
        var failed = results.Count(r => !r.Passed);

        _output.WriteLine($"\nTotal Tests: {results.Count}");
        _output.WriteLine($"Passed: {passed}");
        _output.WriteLine($"Failed: {failed}");
        _output.WriteLine($"Pass Rate: {(passed * 100.0 / results.Count):F1}%");

        if (failed > 0)
        {
            _output.WriteLine("\nFailed Tests:");
            foreach (var result in results.Where(r => !r.Passed))
            {
                _output.WriteLine($"  - {result.TestId}: {result.Description}");
                if (result.Error != null)
                {
                    _output.WriteLine($"    Error: {result.Error}");
                }
            }
        }

        _output.WriteLine("\n========================================");

        // Assert all tests passed
        failed.Should().Be(0, "All QA tests should pass");
    }

    private record QaTestResult(string TestId, string Description, bool Passed, string? Error);

    #endregion
}

/// <summary>
/// Validation helpers for manual testing and verification.
/// </summary>
public static class BuyBoxQaValidation
{
    /// <summary>
    /// Validates a BuyBox selection result against expected outcomes.
    /// </summary>
    public static ValidationResult ValidateResult(
        BuyBoxSelectionResult result,
        decimal purchaseCost,
        decimal buyBoxPrice,
        BuyBoxConfiguration config)
    {
        var issues = new List<string>();

        // Calculate expected min profit price
        var marginMultiplier = 1m + (config.MinimumProfitPercentage / 100m);
        var totalFeeRate = (config.CommissionRate + config.InfrastructureFeeRate) / 100m;
        var expectedMinPrice = Math.Floor(
            ((purchaseCost * marginMultiplier) + config.DeliveryCost) / (1m - totalFeeRate) / config.RoundPriceUnit
        ) * config.RoundPriceUnit;

        // Validate min profit price
        if (result.MinProfitPrice.HasValue && result.MinProfitPrice != expectedMinPrice)
        {
            issues.Add($"MinProfitPrice mismatch: expected {expectedMinPrice:N0}, got {result.MinProfitPrice:N0}");
        }

        // Validate recommended price
        if (result.RecommendedPrice.HasValue && result.MinProfitPrice.HasValue)
        {
            if (result.RecommendedPrice < result.MinProfitPrice)
            {
                issues.Add($"RecommendedPrice ({result.RecommendedPrice:N0}) below MinProfitPrice ({result.MinProfitPrice:N0})");
            }
        }

        // Validate undercut
        var expectedUndercut = buyBoxPrice - config.UndercutAmount;
        expectedUndercut = Math.Floor(expectedUndercut / config.RoundPriceUnit) * config.RoundPriceUnit;

        if (result.CanWinBuyBox && result.RecommendedPrice != expectedUndercut && result.RecommendedPrice != result.MinProfitPrice)
        {
            issues.Add($"Undercut calculation error: expected {expectedUndercut:N0} or {result.MinProfitPrice:N0}");
        }

        // Validate winner detection
        if (result.Success && result.Winner == null)
        {
            issues.Add("Success=true but no winner detected");
        }

        return new ValidationResult(issues.Count == 0, issues);
    }

    public record ValidationResult(bool IsValid, List<string> Issues);
}
