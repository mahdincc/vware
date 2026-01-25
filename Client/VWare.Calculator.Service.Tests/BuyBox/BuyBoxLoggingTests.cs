using FluentAssertions;
using VWare.Calculator.Service.Infrastructure.BuyBox;
using VWare.Calculator.Service.Infrastructure.BuyBox.Logging;
using Xunit;

namespace VWare.Calculator.Service.Tests.BuyBox;

/// <summary>
/// Tests for BuyBox decision logging.
/// Validates that log model fields are populated correctly.
/// Does not assert Serilog sink output - only tests model population.
/// </summary>
public class BuyBoxLoggingTests
{
    #region Success Status Tests

    [Fact]
    public void logs_emitted_for_Success_status()
    {
        // Arrange
        var result = BuyBoxSelectionResult.CreateSuccess(
            BuyBoxTestFixtures.CreateCompetitorOffer(price: 1_000_000m),
            recommendedPrice: 995_000m,
            minProfitPrice: 700_000m,
            canWin: true,
            new List<BuyBoxOffer>
            {
                BuyBoxTestFixtures.CreateCompetitorOffer(price: 1_000_000m),
                BuyBoxTestFixtures.CreateCompetitorOffer(price: 1_100_000m)
            });

        // Act
        var log = BuyBoxDecisionLog.FromResult(
            "prod-001", "prod-001|مشکی", 500_000m, result, DateTimeOffset.UtcNow);

        // Assert
        log.Status.Should().Be("Success");
        log.ReasonCodes.Should().Contain("Success");
        log.ReasonCodes.Should().Contain("CAN_WIN");
    }

    [Fact]
    public void logs_emitted_for_VWareAlreadyWinner_status()
    {
        // Arrange
        var vwareOffer = BuyBoxTestFixtures.CreateVWareOffer(price: 900_000m);
        var result = BuyBoxSelectionResult.CreateVWareWinner(
            vwareOffer,
            new List<BuyBoxOffer> { vwareOffer });

        // Act
        var log = BuyBoxDecisionLog.FromResult(
            "prod-001", "prod-001|مشکی", 500_000m, result, DateTimeOffset.UtcNow);

        // Assert
        log.Status.Should().Be("VWareAlreadyWinner");
        log.ReasonCodes.Should().Contain("VWareAlreadyWinner");
        log.ReasonCodes.Should().Contain("VWARE_IS_WINNER");
    }

    #endregion

    #region CannotWinProfitably Status Tests

    [Fact]
    public void logs_emitted_for_MinProfitViolation_status()
    {
        // Arrange
        var result = BuyBoxSelectionResult.CreateMinProfitViolation(
            BuyBoxTestFixtures.CreateCompetitorOffer(price: 600_000m),
            minProfitPrice: 700_000m,
            requiredPrice: 595_000m,
            new List<BuyBoxOffer>
            {
                BuyBoxTestFixtures.CreateCompetitorOffer(price: 600_000m)
            });

        // Act
        var log = BuyBoxDecisionLog.FromResult(
            "prod-001", "prod-001|مشکی", 500_000m, result, DateTimeOffset.UtcNow);

        // Assert
        log.Status.Should().Be("MinProfitViolation");
        log.ReasonCodes.Should().Contain("MinProfitViolation");
        log.ReasonCodes.Should().Contain("CANNOT_WIN_PROFITABLY");
        log.ReasonCodes.Should().Contain("MIN_PROFIT_VIOLATION");
    }

    #endregion

    #region NoOffers / InvalidInput Status Tests

    [Fact]
    public void logs_emitted_for_NoOffers_status()
    {
        // Arrange
        var result = BuyBoxSelectionResult.CreateFailure(
            BuyBoxSelectionReason.NoOffers, "No offers");

        // Act
        var log = BuyBoxDecisionLog.FromResult(
            "prod-001", "prod-001|مشکی", null, result, DateTimeOffset.UtcNow);

        // Assert
        log.Status.Should().Be("NoOffers");
        log.ReasonCodes.Should().Contain("NoOffers");
        log.ReasonCodes.Should().Contain("NO_COMPETITION");
    }

    [Fact]
    public void logs_emitted_for_NoMatchingOffers_status()
    {
        // Arrange
        var result = BuyBoxSelectionResult.CreateFailure(
            BuyBoxSelectionReason.NoMatchingOffers, "No matching offers", totalCount: 5, filteredCount: 0);

        // Act
        var log = BuyBoxDecisionLog.FromResult(
            "prod-001", "prod-001|مشکی", 500_000m, result, DateTimeOffset.UtcNow);

        // Assert
        log.Status.Should().Be("NoMatchingOffers");
        log.ReasonCodes.Should().Contain("NoMatchingOffers");
        log.ReasonCodes.Should().Contain("NO_COMPETITION");
    }

    #endregion

    #region Field Population Tests

    [Fact]
    public void log_contains_all_required_fields()
    {
        // Arrange
        var offers = BuyBoxTestFixtures.CreateScenarioVWareCanWin();
        var result = BuyBoxSelectionResult.CreateSuccess(
            offers.First(o => !o.IsVWare),
            recommendedPrice: 1_195_000m,
            minProfitPrice: 700_000m,
            canWin: true,
            offers,
            offers.FirstOrDefault(o => o.IsVWare));
        var capturedAt = new DateTimeOffset(2024, 6, 15, 14, 30, 0, TimeSpan.Zero);

        // Act
        var log = BuyBoxDecisionLog.FromResult(
            "prod-001", "prod-001|مشکی", 500_000m, result, capturedAt);

        // Assert
        log.ProductId.Should().Be("prod-001");
        log.VariantKey.Should().Be("prod-001|مشکی");
        log.Cost.Should().Be(500_000m);
        log.MinPrice.Should().Be(700_000m);
        log.BuyBoxPrice.Should().Be(1_200_000m); // Winner price
        log.RecommendedPrice.Should().Be(1_195_000m);
        log.Status.Should().Be("Success");
        log.ReasonCodes.Should().NotBeEmpty();
        log.CompetitorCount.Should().BeGreaterThan(0);
        log.CapturedAt.Should().Be(capturedAt);
    }

    [Fact]
    public void log_handles_null_purchase_cost()
    {
        // Arrange
        var result = BuyBoxSelectionResult.CreateFailure(
            BuyBoxSelectionReason.NoOffers, "No offers");

        // Act
        var log = BuyBoxDecisionLog.FromResult(
            "prod-001", "prod-001|مشکی", null, result, DateTimeOffset.UtcNow);

        // Assert
        log.Cost.Should().BeNull();
        log.ProductId.Should().Be("prod-001");
    }

    [Fact]
    public void log_handles_null_productId_gracefully()
    {
        // Arrange
        var result = BuyBoxSelectionResult.CreateFailure(
            BuyBoxSelectionReason.NoOffers, "No offers");

        // Act
        var log = BuyBoxDecisionLog.FromResult(
            null!, null!, null, result, DateTimeOffset.UtcNow);

        // Assert
        log.ProductId.Should().Be("unknown");
        log.VariantKey.Should().Be("unknown");
    }

    #endregion

    #region Reason Codes Tests

    [Fact]
    public void reason_codes_include_VWARE_IN_MARKET_when_vware_present()
    {
        // Arrange
        var vwareOffer = BuyBoxTestFixtures.CreateVWareOffer(price: 1_100_000m);
        var competitorOffer = BuyBoxTestFixtures.CreateCompetitorOffer(price: 1_000_000m);
        var result = BuyBoxSelectionResult.CreateSuccess(
            competitorOffer,
            recommendedPrice: 995_000m,
            minProfitPrice: 700_000m,
            canWin: true,
            new List<BuyBoxOffer> { vwareOffer, competitorOffer },
            vwareOffer);

        // Act
        var log = BuyBoxDecisionLog.FromResult(
            "prod-001", "prod-001|مشکی", 500_000m, result, DateTimeOffset.UtcNow);

        // Assert
        log.ReasonCodes.Should().Contain("VWARE_IN_MARKET");
    }

    [Fact]
    public void reason_codes_exclude_VWARE_IN_MARKET_when_vware_not_present()
    {
        // Arrange
        var result = BuyBoxSelectionResult.CreateSuccess(
            BuyBoxTestFixtures.CreateCompetitorOffer(price: 1_000_000m),
            recommendedPrice: 995_000m,
            minProfitPrice: 700_000m,
            canWin: true,
            new List<BuyBoxOffer>(),
            null);

        // Act
        var log = BuyBoxDecisionLog.FromResult(
            "prod-001", "prod-001|مشکی", 500_000m, result, DateTimeOffset.UtcNow);

        // Assert
        log.ReasonCodes.Should().NotContain("VWARE_IN_MARKET");
    }

    #endregion

    #region ToDictionary Tests

    [Fact]
    public void to_dictionary_contains_all_properties()
    {
        // Arrange
        var result = BuyBoxSelectionResult.CreateSuccess(
            BuyBoxTestFixtures.CreateCompetitorOffer(price: 1_000_000m),
            recommendedPrice: 995_000m,
            minProfitPrice: 700_000m,
            canWin: true,
            new List<BuyBoxOffer>());
        var log = BuyBoxDecisionLog.FromResult(
            "prod-001", "prod-001|مشکی", 500_000m, result, DateTimeOffset.UtcNow);

        // Act
        var dict = log.ToDictionary();

        // Assert
        dict.Should().ContainKey("productId");
        dict.Should().ContainKey("variantKey");
        dict.Should().ContainKey("cost");
        dict.Should().ContainKey("minPrice");
        dict.Should().ContainKey("buyBoxPrice");
        dict.Should().ContainKey("recommendedPrice");
        dict.Should().ContainKey("status");
        dict.Should().ContainKey("reasonCodes");
        dict.Should().ContainKey("competitorCount");
        dict.Should().ContainKey("capturedAt");
    }

    [Fact]
    public void to_dictionary_values_match_properties()
    {
        // Arrange
        var capturedAt = new DateTimeOffset(2024, 6, 15, 14, 30, 0, TimeSpan.Zero);
        var result = BuyBoxSelectionResult.CreateSuccess(
            BuyBoxTestFixtures.CreateCompetitorOffer(price: 1_000_000m),
            recommendedPrice: 995_000m,
            minProfitPrice: 700_000m,
            canWin: true,
            new List<BuyBoxOffer>());
        var log = BuyBoxDecisionLog.FromResult(
            "prod-001", "prod-001|مشکی", 500_000m, result, capturedAt);

        // Act
        var dict = log.ToDictionary();

        // Assert
        dict["productId"].Should().Be("prod-001");
        dict["variantKey"].Should().Be("prod-001|مشکی");
        dict["cost"].Should().Be(500_000m);
        dict["minPrice"].Should().Be(700_000m);
        dict["status"].Should().Be("Success");
        dict["capturedAt"].Should().Be(capturedAt);
    }

    #endregion

    #region Logger Integration Tests

    [Fact]
    public void logger_can_be_instantiated()
    {
        // Act
        var logger = new BuyBoxLogger();

        // Assert
        logger.Should().NotBeNull();
    }

    [Fact]
    public void logger_log_decision_does_not_throw()
    {
        // Arrange
        var logger = new BuyBoxLogger();
        var result = BuyBoxSelectionResult.CreateSuccess(
            BuyBoxTestFixtures.CreateCompetitorOffer(price: 1_000_000m),
            recommendedPrice: 995_000m,
            minProfitPrice: 700_000m,
            canWin: true,
            new List<BuyBoxOffer>());
        var log = BuyBoxDecisionLog.FromResult(
            "prod-001", "prod-001|مشکی", 500_000m, result, DateTimeOffset.UtcNow);

        // Act
        var act = () => logger.LogDecision(log);

        // Assert
        act.Should().NotThrow();
    }

    [Fact]
    public void logger_log_decision_overload_does_not_throw()
    {
        // Arrange
        var logger = new BuyBoxLogger();
        var result = BuyBoxSelectionResult.CreateSuccess(
            BuyBoxTestFixtures.CreateCompetitorOffer(price: 1_000_000m),
            recommendedPrice: 995_000m,
            minProfitPrice: 700_000m,
            canWin: true,
            new List<BuyBoxOffer>());

        // Act
        var act = () => logger.LogDecision(
            "prod-001", "prod-001|مشکی", 500_000m, result, DateTimeOffset.UtcNow);

        // Assert
        act.Should().NotThrow();
    }

    [Fact]
    public void logger_log_critical_decision_does_not_throw()
    {
        // Arrange
        var logger = new BuyBoxLogger();
        var result = BuyBoxSelectionResult.CreateMinProfitViolation(
            BuyBoxTestFixtures.CreateCompetitorOffer(price: 600_000m),
            minProfitPrice: 700_000m,
            requiredPrice: 595_000m,
            new List<BuyBoxOffer>());
        var log = BuyBoxDecisionLog.FromResult(
            "prod-001", "prod-001|مشکی", 500_000m, result, DateTimeOffset.UtcNow);

        // Act
        var act = () => logger.LogCriticalDecision(log, "Price war detected");

        // Assert
        act.Should().NotThrow();
    }

    #endregion
}
