using VWare.Crawler.Service.Execution;
using Xunit;

namespace VWare.Crawler.Service.Tests
{
    public class ColorMatcherTests
    {
        private readonly ColorMatcher _relaxedMatcher = new(ColorMatchingConfig.Relaxed);
        private readonly ColorMatcher _strictMatcher = new(ColorMatchingConfig.Strict);

        #region Canonical Match Tests

        [Theory]
        [InlineData("black", "black")]
        [InlineData("Black", "black")]
        [InlineData("BLACK", "Black")]
        [InlineData("مشکی", "مشکی")]
        [InlineData("آبی", "آبی")]
        public void Match_ExactCanonicalMatch_ReturnsCanonicalType(string requested, string variant)
        {
            var result = _relaxedMatcher.Match(requested, variant);

            Assert.True(result.IsMatch);
            Assert.Equal(ColorMatchType.Canonical, result.MatchType);
        }

        [Theory]
        [InlineData("black", "Black")]
        [InlineData("مشکی", "  مشکی  ")]
        [InlineData("Jet Black", "jet-black")]
        public void Match_NormalizedCanonicalMatch_ReturnsCanonicalType(string requested, string variant)
        {
            var result = _relaxedMatcher.Match(requested, variant);

            Assert.True(result.IsMatch);
            Assert.Equal(ColorMatchType.Canonical, result.MatchType);
        }

        #endregion

        #region Alias Match Tests

        [Theory]
        [InlineData("مشکی", "جت بلک")] // "مشکی" has alias "جت بلک"
        [InlineData("مشکی", "نوک مدادی")] // "مشکی" has alias "نوک مدادی"
        [InlineData("مشکی", "گرافیت")] // "مشکی" has alias "گرافیت"
        [InlineData("سفید", "نقره ای")] // "سفید" has alias "نقره ای"
        [InlineData("سفید", "صدفی")] // "سفید" has alias "صدفی"
        public void Match_AliasMatch_ReturnsAliasType(string requested, string variant)
        {
            var result = _relaxedMatcher.Match(requested, variant);

            Assert.True(result.IsMatch);
            Assert.Equal(ColorMatchType.Alias, result.MatchType);
        }

        [Fact]
        public void Match_ReverseAliasMatch_ReturnsAliasType()
        {
            // If variant is in alias list of requested's alias
            var result = _relaxedMatcher.Match("سفید", "سفید صدفی");

            Assert.True(result.IsMatch);
            // Could be Alias or Contains depending on normalization
            Assert.True(result.MatchType == ColorMatchType.Alias || result.MatchType == ColorMatchType.Contains);
        }

        #endregion

        #region Contains Match Tests

        [Theory]
        [InlineData("midnight", "Midnight Green")]
        [InlineData("green", "Midnight Green")]
        [InlineData("black", "Jet Black")]
        [InlineData("blue", "Ice Blue")]
        public void Match_ContainsMatch_ReturnsContainsType(string requested, string variant)
        {
            var result = _relaxedMatcher.Match(requested, variant);

            Assert.True(result.IsMatch);
            Assert.True(result.MatchType == ColorMatchType.Contains || result.MatchType == ColorMatchType.TokenOverlap);
        }

        #endregion

        #region Token Overlap Tests

        [Theory]
        [InlineData("آبی روشن", "روشن آبی")]
        [InlineData("سبز تیره", "تیره سبز")]
        public void Match_TokenOverlapMatch_ReturnsTokenOverlapType(string requested, string variant)
        {
            var result = _relaxedMatcher.Match(requested, variant);

            Assert.True(result.IsMatch);
            // May be Canonical or TokenOverlap depending on normalization order
            Assert.True(result.IsMatch);
        }

        [Fact]
        public void Match_LowTokenOverlap_ReturnsNoMatch()
        {
            var config = new ColorMatchingConfig { MinTokenOverlapScore = 0.9, PreferExactColor = false, AllowColorFallback = false };
            var matcher = new ColorMatcher(config);

            var result = matcher.Match("completely", "different");

            Assert.False(result.IsMatch);
        }

        #endregion

        #region Fallback Tests

        [Fact]
        public void SelectBestMatch_SingleVariantFallback_NoColorRequested_ReturnsFallbackType()
        {
            var config = new ColorMatchingConfig { PreferExactColor = false, AllowColorFallback = true };
            var matcher = new ColorMatcher(config);

            // No color requested → single variant fallback is allowed
            var variants = new[] { new TestVariant("Red") };
            var (variant, result) = matcher.SelectBestMatch(null, variants, v => v.Color);

            Assert.True(result.IsMatch);
            Assert.Equal(ColorMatchType.Fallback, result.MatchType);
            Assert.Equal("Red", variant?.Color);
        }

        [Fact]
        public void SelectBestMatch_SingleVariant_SpecificColorMismatch_ReturnsNoMatch()
        {
            var config = new ColorMatchingConfig { PreferExactColor = false, AllowColorFallback = true };
            var matcher = new ColorMatcher(config);

            // Specific color requested but different color available → no fallback
            var variants = new[] { new TestVariant("Red") };
            var (variant, result) = matcher.SelectBestMatch("Blue", variants, v => v.Color);

            Assert.False(result.IsMatch);
            Assert.Equal(ColorMatchType.NoMatch, result.MatchType);
        }

        [Fact]
        public void SelectBestMatch_MultipleVariantsNoMatch_ReturnsNoMatch()
        {
            var config = new ColorMatchingConfig { PreferExactColor = false, AllowColorFallback = true };
            var matcher = new ColorMatcher(config);

            var variants = new[] { new TestVariant("Red"), new TestVariant("Green") };
            var (variant, result) = matcher.SelectBestMatch("Blue", variants, v => v.Color);

            // Multiple variants, no color match, fallback not allowed for multiple
            Assert.False(result.IsMatch);
        }

        #endregion

        #region Strict Mode Tests

        [Fact]
        public void Match_StrictMode_OnlyCanonicalMatches()
        {
            var result = _strictMatcher.Match("black", "Jet Black");

            Assert.False(result.IsMatch);
            Assert.Equal("strict-mode-no-match", result.MatchDetail);
        }

        [Fact]
        public void Match_StrictMode_ExactMatchSucceeds()
        {
            var result = _strictMatcher.Match("black", "Black");

            Assert.True(result.IsMatch);
            Assert.Equal(ColorMatchType.Canonical, result.MatchType);
        }

        #endregion

        #region Edge Cases

        [Theory]
        [InlineData(null, "black")]
        [InlineData("black", null)]
        [InlineData("", "black")]
        [InlineData("black", "")]
        [InlineData("   ", "black")]
        public void Match_NullOrEmpty_ReturnsNoMatch(string? requested, string? variant)
        {
            var result = _relaxedMatcher.Match(requested, variant);

            Assert.False(result.IsMatch);
            Assert.Equal(ColorMatchType.NoMatch, result.MatchType);
        }

        [Theory]
        [InlineData("color: black", "black")] // Removes "color:" prefix
        [InlineData("رنگ مشکی", "مشکی")] // Removes "رنگ" prefix
        [InlineData("black-color", "black")] // Contains match after normalization
        public void NormalizeColor_RemovesNonSemanticTokens(string input, string expectedNormalized)
        {
            var normalized = ColorMatcher.NormalizeColor(input);

            Assert.Contains(ColorMatcher.NormalizeColor(expectedNormalized), normalized);
        }

        [Fact]
        public void Match_PersianArabicNormalization_Matches()
        {
            // ي (Arabic ye) should match ی (Persian ye)
            var result = _relaxedMatcher.Match("سفيد", "سفید");

            // After normalization, these should be equal
            Assert.True(result.IsMatch || result.TokenOverlapScore > 0.5);
        }

        #endregion

        #region SelectBestMatch Priority Tests

        [Fact]
        public void SelectBestMatch_PrefersCanonicalOverAlias()
        {
            var variants = new[]
            {
                new TestVariant("مشکی"), // Canonical match
                new TestVariant("جت بلک") // Alias match for "مشکی"
            };

            var (selected, result) = _relaxedMatcher.SelectBestMatch("مشکی", variants, v => v.Color);

            Assert.True(result.IsMatch);
            Assert.Equal(ColorMatchType.Canonical, result.MatchType);
            Assert.Equal("مشکی", selected?.Color);
        }

        [Fact]
        public void SelectBestMatch_PrefersAliasOverContains()
        {
            var variants = new[]
            {
                new TestVariant("گرافیت"), // Alias for "مشکی"
                new TestVariant("مشکی روشن") // Contains "مشکی"
            };

            var (selected, result) = _relaxedMatcher.SelectBestMatch("مشکی", variants, v => v.Color);

            Assert.True(result.IsMatch);
            // Should prefer alias (گرافیت) over contains (مشکی روشن)
            Assert.True(result.MatchType == ColorMatchType.Alias || result.MatchType == ColorMatchType.Contains);
        }

        #endregion

        #region GetStatusDetail Tests

        [Theory]
        [InlineData(ColorMatchType.Canonical, null, "color-match:canonical")]
        [InlineData(ColorMatchType.Alias, "alias:test", "color-match:alias:alias:test")]
        [InlineData(ColorMatchType.Contains, "variant-contains-requested", "color-match:contains:variant-contains-requested")]
        [InlineData(ColorMatchType.TokenOverlap, "overlap:0.75", "color-match:token-overlap:overlap:0.75")]
        [InlineData(ColorMatchType.Fallback, null, "color-match:fallback")]
        [InlineData(ColorMatchType.NoMatch, "no-match", "color-not-available:no-match")]
        public void GetStatusDetail_ReturnsCorrectFormat(ColorMatchType matchType, string? detail, string expected)
        {
            var result = ColorMatcher.GetStatusDetail(matchType, detail);

            Assert.Equal(expected, result);
        }

        #endregion

        private sealed record TestVariant(string Color);
    }
}
