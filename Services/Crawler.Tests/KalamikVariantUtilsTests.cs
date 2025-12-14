using System.Collections.Generic;
using Crawler.Models.Shops;
using Xunit;

namespace Crawler.Tests
{
    public class KalamikVariantUtilsTests
    {
        [Theory]
        [InlineData("گارانتی ۱۸ ماهه شرکتی", 18)]
        [InlineData("18 ماه تضمین اصالت", 18)]
        [InlineData("گارانتی 12 + بیمه", 12)]
        public void ExtractWarrantyMonths_ShouldParseDigits(string input, int expected)
        {
            var result = KalamikVariantUtils.ExtractWarrantyMonths(input);
            Assert.Equal(expected, result);
        }

        [Fact]
        public void SelectWarrantyOption_ShouldMatchDesiredMonths()
        {
            var options = new List<KalamikWarrantyOption>
            {
                new("گارانتی 12 ماهه", 12, true),
                new("گارانتی 18 ماهه", 18, false)
            };

            var selected = KalamikVariantUtils.SelectWarrantyOption(options, 18);
            Assert.NotNull(selected);
            Assert.Equal(18, selected!.Months);
            Assert.Equal("گارانتی 18 ماهه", selected.Label);
        }

        [Fact]
        public void SelectWarrantyOption_ShouldFallbackToSelected()
        {
            var options = new List<KalamikWarrantyOption>
            {
                new("گارانتی 12 ماهه", 12, false),
                new("گارانتی 18 ماهه", 18, true)
            };

            var selected = KalamikVariantUtils.SelectWarrantyOption(options, 24);
            Assert.NotNull(selected);
            Assert.Equal(18, selected!.Months);
        }

        [Fact]
        public void FindPreferredColor_ShouldMatchByTitle()
        {
            var options = new List<KalamikColorOption>
            {
                new() { Id = "1", Title = "مشکی براق", IsDefault = true },
                new() { Id = "2", Title = "آبی آسمانی" }
            };

            var selected = KalamikVariantUtils.FindPreferredColor(options, "آبی");
            Assert.NotNull(selected);
            Assert.Equal("2", selected!.Id);
        }
    }
}
