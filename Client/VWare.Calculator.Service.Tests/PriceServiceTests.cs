using FluentAssertions;
using VWare.Calculator.Service.Infrastructure;
using Xunit;

namespace VWare.Calculator.Service.Tests;

/// <summary>
/// Unit tests for Price service helper methods.
/// Tests warranty extraction, color matching, and related utilities.
/// </summary>
public class PriceServiceTests
{
    #region ExtractWarrantyMonths Tests

    [Theory]
    [InlineData("12 ماه گارانتی", 12)]
    [InlineData("گارانتی 18 ماه", 18)]
    [InlineData("24 ماه", 24)]
    [InlineData("6", 6)]
    public void ExtractWarrantyMonths_WithPersianText_ReturnsCorrectMonths(string warranty, int expectedMonths)
    {
        // Act
        var result = Price.ExtractWarrantyMonths(warranty);

        // Assert
        result.Should().Be(expectedMonths);
    }

    [Theory]
    [InlineData("12 months warranty", 12)]
    [InlineData("warranty 18 months", 18)]
    [InlineData("24 month", 24)]
    [InlineData("6 months", 6)]
    public void ExtractWarrantyMonths_WithEnglishText_ReturnsCorrectMonths(string warranty, int expectedMonths)
    {
        // Act
        var result = Price.ExtractWarrantyMonths(warranty);

        // Assert
        result.Should().Be(expectedMonths);
    }

    [Theory]
    [InlineData("۱۲ ماه", 12)]  // Persian numerals
    [InlineData("۱۸ ماه گارانتی", 18)]
    [InlineData("گارانتی ۲۴ ماهه", 24)]
    public void ExtractWarrantyMonths_WithPersianNumerals_ReturnsCorrectMonths(string warranty, int expectedMonths)
    {
        // Act
        var result = Price.ExtractWarrantyMonths(warranty);

        // Assert
        result.Should().Be(expectedMonths);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("گارانتی")]  // No number
    [InlineData("warranty only")]  // No number
    public void ExtractWarrantyMonths_WithInvalidInput_ReturnsNull(string? warranty)
    {
        // Act
        var result = Price.ExtractWarrantyMonths(warranty);

        // Assert
        result.Should().BeNull();
    }

    [Theory]
    [InlineData("0 ماه")]  // Zero months - should return null per method logic
    public void ExtractWarrantyMonths_WithZeroMonths_ReturnsNull(string warranty)
    {
        // Act
        var result = Price.ExtractWarrantyMonths(warranty);

        // Assert
        result.Should().BeNull();
    }

    [Fact]
    public void ExtractWarrantyMonths_WithNegativeNumber_ExtractsDigitsOnly()
    {
        // Note: The regex extracts digits, so "-12" becomes "12"
        // This is acceptable since negative warranty months don't exist in practice
        var result = Price.ExtractWarrantyMonths("-12 ماه");

        // The regex extracts "12" from the string
        result.Should().Be(12);
    }

    #endregion

    #region MatchesColor Tests (Substring/Alias Matching)

    [Theory]
    [InlineData("مشکی", "مشکی", true)]  // Exact match
    [InlineData("سفید", "سفید", true)]
    [InlineData("آبی", "آبی", true)]
    public void MatchesColor_ExactMatch_ReturnsTrue(string variantColor, string colorFilter, bool expected)
    {
        // Act
        var result = Price.MatchesColor(variantColor, colorFilter);

        // Assert
        result.Should().Be(expected);
    }

    [Theory]
    [InlineData("مشکی مات", "مشکی", true)]  // Substring match
    [InlineData("آبی نفتی", "آبی", true)]
    [InlineData("سفید صدفی", "سفید", true)]
    public void MatchesColor_SubstringMatch_ReturnsTrue(string variantColor, string colorFilter, bool expected)
    {
        // Act
        var result = Price.MatchesColor(variantColor, colorFilter);

        // Assert
        result.Should().Be(expected);
    }

    [Theory]
    [InlineData("مشکی", "سفید", false)]  // No match
    [InlineData("آبی", "قرمز", false)]
    [InlineData("سبز", "زرد", false)]
    public void MatchesColor_NoMatch_ReturnsFalse(string variantColor, string colorFilter, bool expected)
    {
        // Act
        var result = Price.MatchesColor(variantColor, colorFilter);

        // Assert
        result.Should().Be(expected);
    }

    [Theory]
    [InlineData(null, "مشکی")]
    [InlineData("", "مشکی")]
    [InlineData("  ", "مشکی")]
    [InlineData("مشکی", null)]
    [InlineData("مشکی", "")]
    [InlineData("مشکی", "  ")]
    public void MatchesColor_WithNullOrEmpty_ReturnsFalse(string? variantColor, string? colorFilter)
    {
        // Act
        var result = Price.MatchesColor(variantColor!, colorFilter!);

        // Assert
        result.Should().BeFalse();
    }

    [Fact]
    public void MatchesColor_CaseInsensitive_ReturnsTrue()
    {
        // Arrange
        var variantColor = "BLACK";
        var colorFilter = "black";

        // Act
        var result = Price.MatchesColor(variantColor, colorFilter);

        // Assert
        result.Should().BeTrue();
    }

    #endregion

    #region MatchesColorExact Tests (Unicode Normalized Exact Matching)

    [Theory]
    [InlineData("مشکی", "مشکی", true)]
    [InlineData("سفید", "سفید", true)]
    [InlineData("آبی", "آبی", true)]
    public void MatchesColorExact_ExactMatch_ReturnsTrue(string variantColor, string colorFilter, bool expected)
    {
        // Act
        var result = Price.MatchesColorExact(variantColor, colorFilter);

        // Assert
        result.Should().Be(expected);
    }

    [Theory]
    [InlineData("  مشکی  ", "مشکی", true)]  // Trimmed match
    [InlineData("مشکی", "  مشکی  ", true)]
    public void MatchesColorExact_WithWhitespace_TrimsAndMatches(string variantColor, string colorFilter, bool expected)
    {
        // Act
        var result = Price.MatchesColorExact(variantColor, colorFilter);

        // Assert
        result.Should().Be(expected);
    }

    [Theory]
    [InlineData("مشکی مات", "مشکی", false)]  // Substring should NOT match in exact mode
    [InlineData("آبی نفتی", "آبی", false)]
    public void MatchesColorExact_SubstringMatch_ReturnsFalse(string variantColor, string colorFilter, bool expected)
    {
        // Act
        var result = Price.MatchesColorExact(variantColor, colorFilter);

        // Assert
        result.Should().Be(expected);
    }

    [Theory]
    [InlineData("آبی", "ابی", true)]   // آ vs ا normalization
    [InlineData("مشكی", "مشکی", true)] // ك vs ک normalization (Arabic vs Persian Kaf)
    [InlineData("ابي", "ابی", true)]  // ي vs ی normalization (Arabic vs Persian Ya)
    public void MatchesColorExact_WithPersianArabicVariations_Normalizes(string variantColor, string colorFilter, bool expected)
    {
        // Act
        var result = Price.MatchesColorExact(variantColor, colorFilter);

        // Assert
        result.Should().Be(expected);
    }

    [Theory]
    [InlineData(null, "مشکی")]
    [InlineData("", "مشکی")]
    [InlineData("  ", "مشکی")]
    [InlineData("مشکی", null)]
    [InlineData("مشکی", "")]
    [InlineData("مشکی", "  ")]
    public void MatchesColorExact_WithNullOrEmpty_ReturnsFalse(string? variantColor, string? colorFilter)
    {
        // Act
        var result = Price.MatchesColorExact(variantColor!, colorFilter!);

        // Assert
        result.Should().BeFalse();
    }

    #endregion

    #region SelectSupplierPrice Tests

    [Fact]
    public void SelectSupplierPrice_NullProduct_ReturnsNull()
    {
        // Act
        var result = Price.SelectSupplierPrice(null!, Domains.Enums.Shop.SnappShop);

        // Assert
        result.Should().BeNull();
    }

    [Fact]
    public void SelectSupplierPrice_GooshiOnline_UsesPrice()
    {
        // Arrange
        var product = new Domains.Product
        {
            Price = 1_000_000,
            PriceWithDiscount = 900_000  // Should be ignored for GooshiOnline
        };

        // Act
        var result = Price.SelectSupplierPrice(product, Domains.Enums.Shop.GooshiOnline);

        // Assert
        result.Should().Be(1_000_000);
    }

    [Fact]
    public void SelectSupplierPrice_OtherShop_PrefersPriceWithDiscount()
    {
        // Arrange
        var product = new Domains.Product
        {
            Price = 1_000_000,
            PriceWithDiscount = 900_000
        };

        // Act
        var result = Price.SelectSupplierPrice(product, Domains.Enums.Shop.Zitro);

        // Assert
        result.Should().Be(900_000);
    }

    [Fact]
    public void SelectSupplierPrice_NoPriceWithDiscount_FallsBackToPrice()
    {
        // Arrange
        var product = new Domains.Product
        {
            Price = 1_000_000,
            PriceWithDiscount = 0
        };

        // Act
        var result = Price.SelectSupplierPrice(product, Domains.Enums.Shop.Zitro);

        // Assert
        result.Should().Be(1_000_000);
    }

    [Fact]
    public void SelectSupplierPrice_NoPrices_ReturnsNull()
    {
        // Arrange
        var product = new Domains.Product
        {
            Price = 0,
            PriceWithDiscount = 0
        };

        // Act
        var result = Price.SelectSupplierPrice(product, Domains.Enums.Shop.Zitro);

        // Assert
        result.Should().BeNull();
    }

    #endregion
}
