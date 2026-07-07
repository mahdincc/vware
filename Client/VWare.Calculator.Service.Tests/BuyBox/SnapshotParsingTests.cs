using FluentAssertions;
using VWare.Calculator.Service.Infrastructure.BuyBox;
using VWare.Calculator.Service.Infrastructure.BuyBox.Snapshot;
using VWare.Calculator.Service.Infrastructure;
using Xunit;

namespace VWare.Calculator.Service.Tests.BuyBox;

/// <summary>
/// Contract tests for SnappShop API snapshot parsing.
/// Verifies parsing behavior against fixture files.
/// Uses xUnit - no NUnit APIs.
/// </summary>
public class SnapshotParsingTests
{
    private readonly string _fixturesPath;
    private readonly BuyBoxConfiguration _config;

    public SnapshotParsingTests()
    {
        // Use AppContext.BaseDirectory for xUnit compatibility
        _fixturesPath = Path.Combine(
            AppContext.BaseDirectory,
            "Fixtures", "SnappshopSnapshots");
        _config = BuyBoxTestFixtures.DefaultConfig;
    }

    #region Offers Count Tests

    [Fact]
    public void parses_offers_count_from_full_product()
    {
        // Arrange
        var json = LoadFixture("full_product.json");
        var key = ProductKey.FromProductId("prod-001");

        // Act
        var snapshot = SnapshotParser.Parse(json, key, _config);

        // Assert
        snapshot.OffersCount.Should().Be(4, "full_product.json has 4 total offers across 2 variants");
    }

    [Fact]
    public void parses_offers_count_for_minimal_product()
    {
        // Arrange
        var json = LoadFixture("minimal_product.json");
        var key = ProductKey.FromProductId("prod-minimal");

        // Act
        var snapshot = SnapshotParser.Parse(json, key, _config);

        // Assert
        snapshot.OffersCount.Should().Be(1);
    }

    [Fact]
    public void returns_zero_offers_for_empty_response()
    {
        // Arrange
        var json = LoadFixture("empty_response.json");
        var key = ProductKey.FromProductId("prod-empty");

        // Act
        var snapshot = SnapshotParser.Parse(json, key, _config);

        // Assert
        snapshot.OffersCount.Should().Be(0);
    }

    #endregion

    #region BuyBox Winner Tests

    [Fact]
    public void extracts_buybox_offer_id_and_price()
    {
        // Arrange
        var json = LoadFixture("full_product.json");
        var key = ProductKey.FromProductId("prod-001");

        // Act
        var snapshot = SnapshotParser.Parse(json, key, _config);

        // Assert
        snapshot.DerivedWinner.Should().NotBeNull();
        snapshot.DerivedWinner!.VendorProductInfoId.Should().NotBeNullOrEmpty();
        snapshot.BuyBoxPrice.Should().BeGreaterThan(0);
    }

    [Fact]
    public void derived_winner_is_lowest_priced_in_stock_offer()
    {
        // Arrange
        var json = LoadFixture("full_product.json");
        var key = ProductKey.FromProductId("prod-001");

        // Act
        var snapshot = SnapshotParser.Parse(json, key, _config);

        // Assert
        // vpi-001 has special_price 950000, which should be the lowest
        snapshot.DerivedWinner!.VendorProductInfoId.Should().Be("vpi-001");
        snapshot.BuyBoxPrice.Should().Be(950000m);
    }

    #endregion

    #region Effective Price Tests

    [Fact]
    public void computes_effective_price_uses_special_price_when_available()
    {
        // Arrange
        var json = LoadFixture("full_product.json");
        var key = ProductKey.FromProductId("prod-001");

        // Act
        var snapshot = SnapshotParser.Parse(json, key, _config);

        // Assert
        var offerWithSpecialPrice = snapshot.Offers.FirstOrDefault(o => o.VendorProductInfoId == "vpi-001");
        offerWithSpecialPrice.Should().NotBeNull();
        offerWithSpecialPrice!.SpecialPrice.Should().Be(950000m);
        offerWithSpecialPrice.EffectivePrice.Should().Be(950000m, "EffectivePrice should use SpecialPrice when > 0");
    }

    [Fact]
    public void computes_effective_price_uses_base_price_when_no_special_price()
    {
        // Arrange
        var json = LoadFixture("full_product.json");
        var key = ProductKey.FromProductId("prod-001");

        // Act
        var snapshot = SnapshotParser.Parse(json, key, _config);

        // Assert
        var offerWithoutSpecialPrice = snapshot.Offers.FirstOrDefault(o => o.VendorProductInfoId == "vpi-002");
        offerWithoutSpecialPrice.Should().NotBeNull();
        offerWithoutSpecialPrice!.SpecialPrice.Should().BeNull();
        offerWithoutSpecialPrice.EffectivePrice.Should().Be(1100000m, "EffectivePrice should use Price when SpecialPrice is 0 or null");
    }

    [Fact]
    public void effective_price_with_shipping_adds_shipping_cost()
    {
        // Arrange
        var json = LoadFixture("full_product.json");
        var key = ProductKey.FromProductId("prod-001");
        var snapshot = SnapshotParser.Parse(json, key, _config);
        var offer = snapshot.Offers.First();
        var shippingCost = 50000m;

        // Act
        var effectivePriceWithShipping = SnapshotParser.CalculateEffectivePriceWithShipping(offer, shippingCost);

        // Assert
        effectivePriceWithShipping.Should().Be(offer.EffectivePrice + shippingCost);
    }

    [Fact]
    public void effective_price_with_zero_shipping_equals_base_effective_price()
    {
        // Arrange
        var json = LoadFixture("full_product.json");
        var key = ProductKey.FromProductId("prod-001");
        var snapshot = SnapshotParser.Parse(json, key, _config);
        var offer = snapshot.Offers.First();

        // Act
        var effectivePriceWithShipping = SnapshotParser.CalculateEffectivePriceWithShipping(offer, 0);

        // Assert
        effectivePriceWithShipping.Should().Be(offer.EffectivePrice);
    }

    #endregion

    #region Missing Fields Tests

    [Fact]
    public void handles_missing_fields_without_crash()
    {
        // Arrange
        var json = LoadFixture("missing_fields.json");
        var key = ProductKey.FromProductId("prod-missing");

        // Act
        var act = () => SnapshotParser.Parse(json, key, _config);

        // Assert
        act.Should().NotThrow();
    }

    [Fact]
    public void missing_fields_uses_defaults()
    {
        // Arrange
        var json = LoadFixture("missing_fields.json");
        var key = ProductKey.FromProductId("prod-missing");

        // Act
        var snapshot = SnapshotParser.Parse(json, key, _config);

        // Assert
        snapshot.OffersCount.Should().BeGreaterThan(0);
        foreach (var offer in snapshot.Offers)
        {
            offer.Price.Should().BeGreaterThan(0);
            // Missing vendor name defaults to "Unknown"
        }
    }

    [Fact]
    public void invalid_status_returns_empty_snapshot()
    {
        // Arrange
        var json = LoadFixture("invalid_status.json");
        var key = ProductKey.FromProductId("prod-invalid");

        // Act
        var snapshot = SnapshotParser.Parse(json, key, _config);

        // Assert
        snapshot.OffersCount.Should().Be(0);
    }

    [Fact]
    public void null_json_returns_empty_snapshot()
    {
        // Arrange
        var key = ProductKey.FromProductId("prod-null");

        // Act
        var snapshot = SnapshotParser.Parse(null!, key, _config);

        // Assert
        snapshot.OffersCount.Should().Be(0);
    }

    [Fact]
    public void empty_json_returns_empty_snapshot()
    {
        // Arrange
        var key = ProductKey.FromProductId("prod-empty");

        // Act
        var snapshot = SnapshotParser.Parse("", key, _config);

        // Assert
        snapshot.OffersCount.Should().Be(0);
    }

    [Fact]
    public void malformed_json_returns_empty_snapshot()
    {
        // Arrange
        var key = ProductKey.FromProductId("prod-malformed");

        // Act
        var snapshot = SnapshotParser.Parse("{ not valid json", key, _config);

        // Assert
        snapshot.OffersCount.Should().Be(0);
    }

    #endregion

    #region Out of Stock Tests

    [Fact]
    public void out_of_stock_offers_are_flagged()
    {
        // Arrange
        var json = LoadFixture("out_of_stock.json");
        var key = ProductKey.FromProductId("prod-oos");

        // Act
        var snapshot = SnapshotParser.Parse(json, key, _config);

        // Assert
        snapshot.OutOfStockCount.Should().Be(2, "2 out of 3 offers have stock = 0");
        snapshot.InStockCount.Should().Be(1, "1 offer has stock > 0");
    }

    [Fact]
    public void out_of_stock_offers_correctly_detected()
    {
        // Arrange
        var json = LoadFixture("out_of_stock.json");
        var key = ProductKey.FromProductId("prod-oos");

        // Act
        var snapshot = SnapshotParser.Parse(json, key, _config);

        // Assert
        var outOfStockOffers = snapshot.Offers.Where(o => !o.InStock).ToList();
        outOfStockOffers.Should().HaveCount(2);
        outOfStockOffers.Should().OnlyContain(o => o.Stock == 0);
    }

    [Fact]
    public void derived_winner_excludes_out_of_stock()
    {
        // Arrange
        var json = LoadFixture("out_of_stock.json");
        var key = ProductKey.FromProductId("prod-oos");

        // Act
        var snapshot = SnapshotParser.Parse(json, key, _config);

        // Assert
        // The only in-stock offer (vpi-oos-003) should be the winner
        snapshot.DerivedWinner.Should().NotBeNull();
        snapshot.DerivedWinner!.VendorProductInfoId.Should().Be("vpi-oos-003");
        snapshot.DerivedWinner.InStock.Should().BeTrue();
    }

    #endregion

    #region Color Normalization and Variant Key Tests

    [Fact]
    public void normalizes_color_and_builds_variant_key()
    {
        // Arrange
        var key = ProductKey.FromProductAndColor("prod-001", "مشکی");

        // Act & Assert
        key.VariantKey.Should().Be("prod-001|مشکی");
    }

    [Fact]
    public void variant_key_uses_normalized_color()
    {
        // Arrange - using VariantKeyBuilder directly
        var normalizedColor = VariantKeyBuilder.NormalizeColor("مشکی");
        var variantKey = VariantKeyBuilder.Build("prod-001", "مشکی");

        // Assert
        normalizedColor.Should().Be("مشکی");
        variantKey.Should().Be("prod-001|مشکی");
    }

    [Fact]
    public void filters_by_color_name()
    {
        // Arrange
        var json = LoadFixture("multiple_variants.json");
        var key = ProductKey.FromProductAndColor("prod-multi", "مشکی");

        // Act
        var snapshot = SnapshotParser.Parse(json, key, _config);

        // Assert
        snapshot.OffersCount.Should().Be(2, "only black color offers should be included");
        snapshot.Offers.Should().OnlyContain(o => o.ColorName == "مشکی");
    }

    [Fact]
    public void filters_by_variation_id()
    {
        // Arrange
        var json = LoadFixture("multiple_variants.json");
        var key = ProductKey.FromProductAndVariation("prod-multi", "var-red");

        // Act
        var snapshot = SnapshotParser.Parse(json, key, _config);

        // Assert
        snapshot.OffersCount.Should().Be(1, "only red variant offer should be included");
        snapshot.Offers.First().VariationId.Should().Be("var-red");
    }

    [Fact]
    public void variation_id_takes_precedence_over_color_name()
    {
        // Arrange - specify both variation ID and color name
        var json = LoadFixture("multiple_variants.json");
        var key = new ProductKey
        {
            SnappShopProductId = "prod-multi",
            ColorName = "مشکی",  // black
            VariationId = "var-red"  // red - should take precedence
        };

        // Act
        var snapshot = SnapshotParser.Parse(json, key, _config);

        // Assert
        snapshot.OffersCount.Should().Be(1);
        snapshot.Offers.First().VariationId.Should().Be("var-red");
    }

    #endregion

    #region VWare Identification Tests

    [Fact]
    public void identifies_vware_offers()
    {
        // Arrange
        var json = LoadFixture("full_product.json");
        var key = ProductKey.FromProductId("prod-001");

        // Act
        var snapshot = SnapshotParser.Parse(json, key, _config);

        // Assert
        var vwareOffers = snapshot.Offers.Where(o => o.IsVWare).ToList();
        vwareOffers.Should().HaveCount(1);
        vwareOffers.First().VendorProductInfoId.Should().Be("vpi-003");
    }

    #endregion

    #region Capture Time Tests

    [Fact]
    public void snapshot_has_capture_time()
    {
        // Arrange
        var json = LoadFixture("full_product.json");
        var key = ProductKey.FromProductId("prod-001");

        // Act
        var snapshot = SnapshotParser.Parse(json, key, _config);

        // Assert
        snapshot.CapturedAt.Should().BeCloseTo(DateTimeOffset.UtcNow, TimeSpan.FromSeconds(5));
    }

    [Fact]
    public void snapshot_respects_explicit_capture_time()
    {
        // Arrange
        var json = LoadFixture("full_product.json");
        var key = ProductKey.FromProductId("prod-001");
        var explicitTime = new DateTimeOffset(2024, 1, 15, 10, 30, 0, TimeSpan.Zero);

        // Act
        var snapshot = SnapshotParser.Parse(json, key, _config, explicitTime);

        // Assert
        snapshot.CapturedAt.Should().Be(explicitTime);
    }

    #endregion

    private string LoadFixture(string fileName)
    {
        var path = Path.Combine(_fixturesPath, fileName);
        if (!File.Exists(path))
        {
            throw new FileNotFoundException($"Test fixture not found: {path}");
        }
        return File.ReadAllText(path);
    }
}
