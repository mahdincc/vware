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
            // Use reflection to call private IsExactColorMatch
            var method = typeof(CrawlersQaRecordBuilder).GetMethod("IsExactColorMatch", System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.NonPublic);
            Assert.NotNull(method);

            // Both strings are "سفید" (white in Persian) but one has RLM chars inserted
            var withInvisible = "سفید\u200F\u200F";  // with RLM (Right-to-Left Mark)
            var plain = "سفید";                       // plain

            var result = (bool)method.Invoke(null, new object[] { withInvisible, plain })!;
            Assert.True(result);
        }

        [Fact]
        public void ExactMatch_Should_Match_When_LRM_Present()
        {
            var method = typeof(CrawlersQaRecordBuilder).GetMethod("IsExactColorMatch", System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.NonPublic);
            Assert.NotNull(method);

            // LRM (Left-to-Right Mark) should be stripped
            var withLrm = "\u200Eآبی\u200E";  // آبی (blue) with LRM
            var plain = "آبی";

            var result = (bool)method.Invoke(null, new object[] { withLrm, plain })!;
            Assert.True(result);
        }

        [Fact]
        public void ExactMatch_Should_Match_When_ZWNJ_Present()
        {
            var method = typeof(CrawlersQaRecordBuilder).GetMethod("IsExactColorMatch", System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.NonPublic);
            Assert.NotNull(method);

            // ZWNJ (Zero-Width Non-Joiner) commonly used in Persian
            var withZwnj = "می\u200Cشود";  // with ZWNJ
            var plain = "میشود";            // without ZWNJ

            var result = (bool)method.Invoke(null, new object[] { withZwnj, plain })!;
            Assert.True(result);
        }

        [Fact]
        public void ExactMatch_NormalString_Remains()
        {
            var method = typeof(CrawlersQaRecordBuilder).GetMethod("IsExactColorMatch", System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.NonPublic);
            Assert.NotNull(method);

            var result = (bool)method.Invoke(null, new object[] { "Blue", "Blue" })!;
            Assert.True(result);
        }

        [Fact]
        public void ExactMatch_CaseInsensitive()
        {
            var method = typeof(CrawlersQaRecordBuilder).GetMethod("IsExactColorMatch", System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.NonPublic);
            Assert.NotNull(method);

            var result = (bool)method.Invoke(null, new object[] { "BLUE", "blue" })!;
            Assert.True(result);
        }
    }
}
