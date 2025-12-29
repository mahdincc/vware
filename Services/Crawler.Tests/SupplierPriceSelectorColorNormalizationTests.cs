using System.Collections.Generic;
using VWare.Crawler.Service.Execution;
using VWare.Crawler.Service.Sinks;
using Xunit;

namespace Crawler.Tests
{
    public class SupplierPriceSelectorColorNormalizationTests
    {
        [Fact]
        public void ExactMatch_Should_Match_When_Invisible_Format_Chars_Present()
        {
            var selector = new SupplierPriceSelector();
            // Use reflection to call private IsExactColorMatch via delegate
            var method = typeof(SupplierPriceSelector).GetMethod("IsExactColorMatch", System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.NonPublic);
            Assert.NotNull(method);

            var result = (bool)method.Invoke(null, new object[] { "‰ﬁ—Â\u200F\u200F«?", "‰ﬁ—Â «?" })!;
            Assert.True(result);
        }

        [Fact]
        public void AliasMatch_Should_Match_Various_Forms()
        {
            var methodHasAlias = typeof(SupplierPriceSelector).GetMethod("HasAliasColorMatch", System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.NonPublic);
            Assert.NotNull(methodHasAlias);

            // Requested is plain, variant has Persian apostrophe char and invisible formats
            var requested = "‰ﬁ—Â «?";
            var variant1 = "‰ﬁ—Âù«?"; // with U+200C or apostrophe
            var variant2 = "‰ﬁ—Â\u200E\u200E«?"; // with LRM

            var res1 = (bool)methodHasAlias.Invoke(null, new object[] { variant1, requested })!;
            var res2 = (bool)methodHasAlias.Invoke(null, new object[] { variant2, requested })!;

            Assert.True(res1);
            Assert.True(res2);
        }

        [Fact]
        public void ExactMatch_NormalString_Remains()
        {
            var method = typeof(SupplierPriceSelector).GetMethod("IsExactColorMatch", System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.NonPublic);
            Assert.NotNull(method);

            var result = (bool)method.Invoke(null, new object[] { "Blue", "Blue" })!;
            Assert.True(result);
        }
    }
}
