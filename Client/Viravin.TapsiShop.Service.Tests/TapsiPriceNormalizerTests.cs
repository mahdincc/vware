using Viravin.TapsiShop.Service.Core;
using Xunit;

namespace Viravin.TapsiShop.Service.Tests
{
    public class TapsiPriceNormalizerTests
    {
        [Fact]
        public void NormalizeToRial_ConvertsTomanToRial()
        {
            // Arrange
            var priceInToman = 100_000m; // 100,000 Toman
            var multiplier = 10m;

            // Act
            var result = TapsiPriceNormalizer.NormalizeToRial(priceInToman, multiplier);

            // Assert
            Assert.Equal(1_000_000L, result); // 1,000,000 Rial
        }

        [Fact]
        public void NormalizeToRial_RoundsToNearestStep()
        {
            // Arrange
            var priceInToman = 123_456m;
            var multiplier = 10m;
            var roundingStep = 10_000m;

            // Act
            var result = TapsiPriceNormalizer.NormalizeToRial(priceInToman, multiplier, roundingStep);

            // Assert: 1,234,560 -> rounds to 1,230,000
            Assert.Equal(1_230_000L, result);
        }

        [Fact]
        public void NormalizeToRial_RoundsUp_WhenMidpoint()
        {
            // Arrange
            var priceInToman = 125_000m;
            var multiplier = 10m;
            var roundingStep = 100_000m;

            // Act
            var result = TapsiPriceNormalizer.NormalizeToRial(priceInToman, multiplier, roundingStep);

            // Assert: 1,250,000 is midpoint between 1,200,000 and 1,300,000 -> rounds to 1,300,000
            Assert.Equal(1_300_000L, result);
        }

        [Fact]
        public void NormalizeToRial_ReturnsZero_ForNegativePrice()
        {
            // Act
            var result = TapsiPriceNormalizer.NormalizeToRial(-100m);

            // Assert
            Assert.Equal(0L, result);
        }

        [Fact]
        public void NormalizeToRial_ReturnsZero_ForZeroPrice()
        {
            // Act
            var result = TapsiPriceNormalizer.NormalizeToRial(0m);

            // Assert
            Assert.Equal(0L, result);
        }

        [Fact]
        public void NormalizeToRial_EnforcesMinimumRoundingStep()
        {
            // Arrange
            var priceInToman = 100m;
            var multiplier = 10m;
            var roundingStep = 1m; // Too small, should be forced to 10

            // Act
            var result = TapsiPriceNormalizer.NormalizeToRial(priceInToman, multiplier, roundingStep);

            // Assert: 1000 is already multiple of 10
            Assert.Equal(1000L, result);
            Assert.True(result % TapsiPriceNormalizer.MinimumMultiple == 0);
        }

        [Fact]
        public void IsValidRialPrice_ReturnsFalse_ForZero()
        {
            Assert.False(TapsiPriceNormalizer.IsValidRialPrice(0));
        }

        [Fact]
        public void IsValidRialPrice_ReturnsFalse_ForNegative()
        {
            Assert.False(TapsiPriceNormalizer.IsValidRialPrice(-100));
        }

        [Fact]
        public void IsValidRialPrice_ReturnsFalse_ForNonMultipleOf10()
        {
            Assert.False(TapsiPriceNormalizer.IsValidRialPrice(123));
            Assert.False(TapsiPriceNormalizer.IsValidRialPrice(1001));
            Assert.False(TapsiPriceNormalizer.IsValidRialPrice(999));
        }

        [Fact]
        public void IsValidRialPrice_ReturnsTrue_ForValidPrice()
        {
            Assert.True(TapsiPriceNormalizer.IsValidRialPrice(10));
            Assert.True(TapsiPriceNormalizer.IsValidRialPrice(100));
            Assert.True(TapsiPriceNormalizer.IsValidRialPrice(1000));
            Assert.True(TapsiPriceNormalizer.IsValidRialPrice(1_000_000));
        }

        [Fact]
        public void AssertValidRialPrice_Throws_ForInvalidPrice()
        {
            // Zero
            Assert.Throws<ArgumentException>(() =>
                TapsiPriceNormalizer.AssertValidRialPrice(0, "SKU001"));

            // Negative
            Assert.Throws<ArgumentException>(() =>
                TapsiPriceNormalizer.AssertValidRialPrice(-100, "SKU002"));

            // Non-multiple of 10
            Assert.Throws<ArgumentException>(() =>
                TapsiPriceNormalizer.AssertValidRialPrice(123, "SKU003"));
        }

        [Fact]
        public void AssertValidRialPrice_DoesNotThrow_ForValidPrice()
        {
            // Should not throw
            TapsiPriceNormalizer.AssertValidRialPrice(10, "SKU001");
            TapsiPriceNormalizer.AssertValidRialPrice(1_000_000, "SKU002");
        }

        [Fact]
        public void ToLongRial_ConvertsDecimalToLong()
        {
            // Arrange
            var priceRial = 1_234_567.89m;
            var roundingStep = 10_000m;

            // Act
            var result = TapsiPriceNormalizer.ToLongRial(priceRial, roundingStep);

            // Assert: rounds to nearest 10,000
            Assert.Equal(1_230_000L, result);
        }

        [Fact]
        public void ToLongRial_ReturnsZero_ForNegative()
        {
            Assert.Equal(0L, TapsiPriceNormalizer.ToLongRial(-100m));
        }

        [Theory]
        [InlineData(10_000, 10, 10_000)] // Already multiple of 10
        [InlineData(10_005, 10, 10_010)] // Rounds up
        [InlineData(10_004, 10, 10_000)] // Rounds down
        [InlineData(12_345, 100, 12_300)] // Rounds down to 100
        [InlineData(12_350, 100, 12_400)] // Rounds up to 100 (midpoint)
        public void ToLongRial_RoundsCorrectly(decimal input, decimal step, long expected)
        {
            var result = TapsiPriceNormalizer.ToLongRial(input, step);
            Assert.Equal(expected, result);
        }
    }
}
