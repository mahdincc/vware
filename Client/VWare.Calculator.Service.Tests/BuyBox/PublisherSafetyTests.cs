using FluentAssertions;
using VWare.Calculator.Service.Infrastructure.BuyBox;
using VWare.Calculator.Service.Infrastructure.BuyBox.Publisher;
using Xunit;

namespace VWare.Calculator.Service.Tests.BuyBox;

/// <summary>
/// Tests for SnappshopPricePublisher safety guards.
/// No network calls - tests are deterministic.
/// </summary>
public class PublisherSafetyTests
{
    private readonly SnappshopPricePublisher _publisher;
    private readonly BuyBoxConfiguration _config;

    public PublisherSafetyTests()
    {
        _config = BuyBoxTestFixtures.DefaultConfig;
        _publisher = new SnappshopPricePublisher(new PublisherConfiguration());
    }

    #region Blocked Reasons Tests

    [Fact]
    public void rejects_NoOffers_reason()
    {
        // Arrange
        var decision = BuyBoxSelectionResult.CreateFailure(
            BuyBoxSelectionReason.NoOffers, "No offers available");
        var request = new BuyBoxPublishRequest("vpi-001", "prod-001", decision);

        // Act
        var validation = _publisher.ValidateRequest(request);

        // Assert
        validation.IsValid.Should().BeFalse();
        validation.Reason.Should().Contain("NoOffers");
    }

    [Fact]
    public void rejects_NoMatchingOffers_reason()
    {
        // Arrange
        var decision = BuyBoxSelectionResult.CreateFailure(
            BuyBoxSelectionReason.NoMatchingOffers, "No matching offers");
        var request = new BuyBoxPublishRequest("vpi-001", "prod-001", decision);

        // Act
        var validation = _publisher.ValidateRequest(request);

        // Assert
        validation.IsValid.Should().BeFalse();
        validation.Reason.Should().Contain("NoMatchingOffers");
    }

    [Fact]
    public void rejects_MinProfitViolation_reason()
    {
        // Arrange
        var decision = BuyBoxSelectionResult.CreateMinProfitViolation(
            BuyBoxTestFixtures.CreateCompetitorOffer(price: 800_000m),
            minProfitPrice: 900_000m,
            requiredPrice: 795_000m,
            new List<BuyBoxOffer>());
        var request = new BuyBoxPublishRequest("vpi-001", "prod-001", decision);

        // Act
        var validation = _publisher.ValidateRequest(request);

        // Assert
        validation.IsValid.Should().BeFalse();
        validation.Reason.Should().Contain("MinProfitViolation");
    }

    [Fact]
    public void rejects_NoMatchingVariants_reason()
    {
        // Arrange
        var decision = BuyBoxSelectionResult.CreateFailure(
            BuyBoxSelectionReason.NoMatchingVariants, "No matching variants");
        var request = new BuyBoxPublishRequest("vpi-001", "prod-001", decision);

        // Act
        var validation = _publisher.ValidateRequest(request);

        // Assert
        validation.IsValid.Should().BeFalse();
        validation.Reason.Should().Contain("NoMatchingVariants");
    }

    [Theory]
    [InlineData(BuyBoxSelectionReason.NoOffers)]
    [InlineData(BuyBoxSelectionReason.NoMatchingOffers)]
    [InlineData(BuyBoxSelectionReason.MinProfitViolation)]
    [InlineData(BuyBoxSelectionReason.NoMatchingVariants)]
    public void all_blocked_reasons_are_rejected(BuyBoxSelectionReason reason)
    {
        // Assert
        SnappshopPricePublisher.IsBlockedReason(reason).Should().BeTrue();
    }

    [Theory]
    [InlineData(BuyBoxSelectionReason.Success)]
    [InlineData(BuyBoxSelectionReason.VWareAlreadyWinner)]
    [InlineData(BuyBoxSelectionReason.TieBreaker)]
    public void non_blocked_reasons_are_allowed(BuyBoxSelectionReason reason)
    {
        // Assert
        SnappshopPricePublisher.IsBlockedReason(reason).Should().BeFalse();
    }

    #endregion

    #region Price Validation Tests

    [Fact]
    public void rejects_below_minProfitPrice()
    {
        // Arrange
        var decision = new BuyBoxSelectionResult
        {
            Success = true,
            Reason = BuyBoxSelectionReason.Success,
            RecommendedPrice = 500_000m,
            MinProfitPrice = 600_000m,
            CanWinBuyBox = true
        };
        var request = new BuyBoxPublishRequest("vpi-001", "prod-001", decision);

        // Act
        var validation = _publisher.ValidateRequest(request);

        // Assert
        validation.IsValid.Should().BeFalse();
        validation.Reason.Should().Contain("MinProfitPrice");
    }

    [Fact]
    public void rejects_null_recommendedPrice()
    {
        // Arrange
        var decision = new BuyBoxSelectionResult
        {
            Success = true,
            Reason = BuyBoxSelectionReason.Success,
            RecommendedPrice = null,
            CanWinBuyBox = true
        };
        var request = new BuyBoxPublishRequest("vpi-001", "prod-001", decision);

        // Act
        var validation = _publisher.ValidateRequest(request);

        // Assert
        validation.IsValid.Should().BeFalse();
        validation.Reason.Should().Contain("RecommendedPrice is null");
    }

    [Fact]
    public void rejects_zero_recommendedPrice()
    {
        // Arrange
        var decision = new BuyBoxSelectionResult
        {
            Success = true,
            Reason = BuyBoxSelectionReason.Success,
            RecommendedPrice = 0m,
            CanWinBuyBox = true
        };
        var request = new BuyBoxPublishRequest("vpi-001", "prod-001", decision);

        // Act
        var validation = _publisher.ValidateRequest(request);

        // Assert
        validation.IsValid.Should().BeFalse();
        validation.Reason.Should().Contain("must be > 0");
    }

    [Fact]
    public void rejects_negative_recommendedPrice()
    {
        // Arrange
        var decision = new BuyBoxSelectionResult
        {
            Success = true,
            Reason = BuyBoxSelectionReason.Success,
            RecommendedPrice = -100_000m,
            CanWinBuyBox = true
        };
        var request = new BuyBoxPublishRequest("vpi-001", "prod-001", decision);

        // Act
        var validation = _publisher.ValidateRequest(request);

        // Assert
        validation.IsValid.Should().BeFalse();
        validation.Reason.Should().Contain("must be > 0");
    }

    #endregion

    #region Rounding Tests

    [Fact]
    public void always_rounds_to_1000_floor()
    {
        SnappshopPricePublisher.RoundTo1000(1_234_567m).Should().Be(1_234_000m);
        SnappshopPricePublisher.RoundTo1000(1_000m).Should().Be(1_000m);
        SnappshopPricePublisher.RoundTo1000(1_500m).Should().Be(1_000m);
        SnappshopPricePublisher.RoundTo1000(1_999m).Should().Be(1_000m);
        SnappshopPricePublisher.RoundTo1000(2_000m).Should().Be(2_000m);
        SnappshopPricePublisher.RoundTo1000(2_001m).Should().Be(2_000m);
    }

    [Fact]
    public void rounds_small_amounts_to_zero()
    {
        SnappshopPricePublisher.RoundTo1000(999m).Should().Be(0m);
        SnappshopPricePublisher.RoundTo1000(500m).Should().Be(0m);
        SnappshopPricePublisher.RoundTo1000(1m).Should().Be(0m);
    }

    [Fact]
    public void rejects_rounded_below_1000()
    {
        // Arrange
        var decision = new BuyBoxSelectionResult
        {
            Success = true,
            Reason = BuyBoxSelectionReason.Success,
            RecommendedPrice = 999m, // Will round to 0
            CanWinBuyBox = true
        };
        var request = new BuyBoxPublishRequest("vpi-001", "prod-001", decision);

        // Act
        var validation = _publisher.ValidateRequest(request);

        // Assert
        validation.IsValid.Should().BeFalse();
        validation.Reason.Should().Contain("below minimum");
    }

    [Fact]
    public void accepts_price_at_exactly_1000()
    {
        // Arrange
        var decision = new BuyBoxSelectionResult
        {
            Success = true,
            Reason = BuyBoxSelectionReason.Success,
            RecommendedPrice = 1_000m,
            CanWinBuyBox = true
        };
        var request = new BuyBoxPublishRequest("vpi-001", "prod-001", decision);

        // Act
        var validation = _publisher.ValidateRequest(request);

        // Assert
        validation.IsValid.Should().BeTrue();
    }

    [Fact]
    public void accepts_price_slightly_above_1000()
    {
        // Arrange - 1500 rounds to 1000, which is still >= 1000
        var decision = new BuyBoxSelectionResult
        {
            Success = true,
            Reason = BuyBoxSelectionReason.Success,
            RecommendedPrice = 1_500m,
            CanWinBuyBox = true
        };
        var request = new BuyBoxPublishRequest("vpi-001", "prod-001", decision);

        // Act
        var validation = _publisher.ValidateRequest(request);

        // Assert
        validation.IsValid.Should().BeTrue();
    }

    #endregion

    #region Batching Tests

    [Fact]
    public void splits_batches_max_100()
    {
        // Arrange
        var requests = Enumerable.Range(1, 250).Select(i =>
        {
            var decision = new BuyBoxSelectionResult
            {
                Success = true,
                Reason = BuyBoxSelectionReason.Success,
                RecommendedPrice = 1_000_000m,
                MinProfitPrice = 500_000m,
                CanWinBuyBox = true
            };
            return new BuyBoxPublishRequest($"vpi-{i:D3}", $"prod-{i}", decision);
        });

        // Act
        var result = _publisher.BuildPayload(requests);

        // Assert
        result.Batches.Should().HaveCount(3);
        result.Batches[0].Should().HaveCount(100);
        result.Batches[1].Should().HaveCount(100);
        result.Batches[2].Should().HaveCount(50);
    }

    [Fact]
    public void single_batch_for_under_100_items()
    {
        // Arrange
        var requests = Enumerable.Range(1, 50).Select(i =>
        {
            var decision = new BuyBoxSelectionResult
            {
                Success = true,
                Reason = BuyBoxSelectionReason.Success,
                RecommendedPrice = 1_000_000m,
                CanWinBuyBox = true
            };
            return new BuyBoxPublishRequest($"vpi-{i:D3}", $"prod-{i}", decision);
        });

        // Act
        var result = _publisher.BuildPayload(requests);

        // Assert
        result.Batches.Should().HaveCount(1);
        result.Batches[0].Should().HaveCount(50);
    }

    [Fact]
    public void empty_batches_for_no_approved_items()
    {
        // Arrange - all items will be rejected
        var requests = Enumerable.Range(1, 5).Select(i =>
        {
            var decision = BuyBoxSelectionResult.CreateFailure(
                BuyBoxSelectionReason.NoOffers, "No offers");
            return new BuyBoxPublishRequest($"vpi-{i}", $"prod-{i}", decision);
        });

        // Act
        var result = _publisher.BuildPayload(requests);

        // Assert
        result.Approved.Should().BeEmpty();
        result.Batches.Should().BeEmpty();
        result.Rejected.Should().HaveCount(5);
    }

    #endregion

    #region VendorProductInfoId Validation Tests

    [Fact]
    public void rejects_missing_vendor_product_info_id()
    {
        // Arrange
        var decision = new BuyBoxSelectionResult
        {
            Success = true,
            Reason = BuyBoxSelectionReason.Success,
            RecommendedPrice = 1_000_000m,
            CanWinBuyBox = true
        };
        var request = new BuyBoxPublishRequest("", "prod-001", decision);

        // Act
        var validation = _publisher.ValidateRequest(request);

        // Assert
        validation.IsValid.Should().BeFalse();
        validation.Reason.Should().Contain("VendorProductInfoId");
    }

    [Fact]
    public void rejects_null_vendor_product_info_id()
    {
        // Arrange
        var decision = new BuyBoxSelectionResult
        {
            Success = true,
            Reason = BuyBoxSelectionReason.Success,
            RecommendedPrice = 1_000_000m,
            CanWinBuyBox = true
        };
        var request = new BuyBoxPublishRequest(null!, "prod-001", decision);

        // Act
        var validation = _publisher.ValidateRequest(request);

        // Assert
        validation.IsValid.Should().BeFalse();
        validation.Reason.Should().Contain("VendorProductInfoId");
    }

    [Fact]
    public void rejects_whitespace_vendor_product_info_id()
    {
        // Arrange
        var decision = new BuyBoxSelectionResult
        {
            Success = true,
            Reason = BuyBoxSelectionReason.Success,
            RecommendedPrice = 1_000_000m,
            CanWinBuyBox = true
        };
        var request = new BuyBoxPublishRequest("   ", "prod-001", decision);

        // Act
        var validation = _publisher.ValidateRequest(request);

        // Assert
        validation.IsValid.Should().BeFalse();
        validation.Reason.Should().Contain("VendorProductInfoId");
    }

    #endregion

    #region Success Path Tests

    [Fact]
    public void accepts_valid_success_decision()
    {
        // Arrange
        var decision = new BuyBoxSelectionResult
        {
            Success = true,
            Reason = BuyBoxSelectionReason.Success,
            RecommendedPrice = 1_000_000m,
            MinProfitPrice = 500_000m,
            CanWinBuyBox = true
        };
        var request = new BuyBoxPublishRequest("vpi-001", "prod-001", decision);

        // Act
        var validation = _publisher.ValidateRequest(request);

        // Assert
        validation.IsValid.Should().BeTrue();
    }

    [Fact]
    public void accepts_vware_already_winner()
    {
        // Arrange
        var decision = BuyBoxSelectionResult.CreateVWareWinner(
            BuyBoxTestFixtures.CreateVWareOffer(price: 900_000m),
            new List<BuyBoxOffer>());
        var request = new BuyBoxPublishRequest("vpi-001", "prod-001", decision);

        // Act
        var validation = _publisher.ValidateRequest(request);

        // Assert
        validation.IsValid.Should().BeTrue();
    }

    [Fact]
    public void payload_contains_rounded_prices()
    {
        // Arrange
        var decision = new BuyBoxSelectionResult
        {
            Success = true,
            Reason = BuyBoxSelectionReason.Success,
            RecommendedPrice = 1_234_567m,
            CanWinBuyBox = true
        };
        var request = new BuyBoxPublishRequest("vpi-001", "prod-001", decision);

        // Act
        var result = _publisher.BuildPayload(new[] { request });

        // Assert
        result.Approved.Should().HaveCount(1);
        result.Approved[0].Price.Should().Be(1_234_000m);
        result.Approved[0].OriginalRecommendedPrice.Should().Be(1_234_567m);
    }

    #endregion
}
