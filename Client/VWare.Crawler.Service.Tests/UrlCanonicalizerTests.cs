using FluentAssertions;
using VWare.Crawler.Service.Core.AI.Training.Reports;
using Xunit;

namespace VWare.Crawler.Service.Tests;

/// <summary>
/// Tests for UrlCanonicalizer - URL normalization for consistent comparison.
/// </summary>
public class UrlCanonicalizerTests
{
    #region Canonicalize Tests

    [Theory]
    [InlineData(null, "")]
    [InlineData("", "")]
    [InlineData("   ", "")]
    public void Canonicalize_NullOrEmpty_ReturnsEmptyString(string? input, string expected)
    {
        var result = UrlCanonicalizer.Canonicalize(input);
        result.Should().Be(expected);
    }

    [Fact]
    public void Canonicalize_LowercasesHost()
    {
        var result = UrlCanonicalizer.Canonicalize("https://MOBILE140.COM/product");
        result.Should().Be("https://mobile140.com/product");
    }

    [Fact]
    public void Canonicalize_LowercasesPath()
    {
        var result = UrlCanonicalizer.Canonicalize("https://mobile140.com/PRODUCT/Samsung");
        result.Should().Be("https://mobile140.com/product/samsung");
    }

    [Fact]
    public void Canonicalize_RemovesTrailingSlash()
    {
        var result = UrlCanonicalizer.Canonicalize("https://mobile140.com/product/");
        result.Should().Be("https://mobile140.com/product");
    }

    [Fact]
    public void Canonicalize_KeepsSlashForRootPath()
    {
        var result = UrlCanonicalizer.Canonicalize("https://mobile140.com/");
        result.Should().Be("https://mobile140.com/");
    }

    [Fact]
    public void Canonicalize_RemovesFragment()
    {
        var result = UrlCanonicalizer.Canonicalize("https://mobile140.com/product#section");
        result.Should().Be("https://mobile140.com/product");
    }

    [Theory]
    [InlineData("utm_source")]
    [InlineData("utm_medium")]
    [InlineData("utm_campaign")]
    [InlineData("utm_term")]
    [InlineData("utm_content")]
    [InlineData("fbclid")]
    [InlineData("gclid")]
    [InlineData("ref")]
    [InlineData("source")]
    [InlineData("campaign")]
    public void Canonicalize_RemovesTrackingParams(string trackingParam)
    {
        var url = $"https://mobile140.com/product?{trackingParam}=abc123";
        var result = UrlCanonicalizer.Canonicalize(url);
        result.Should().Be("https://mobile140.com/product");
    }

    [Fact]
    public void Canonicalize_KeepsNonTrackingParams()
    {
        var result = UrlCanonicalizer.Canonicalize("https://mobile140.com/product?color=black&size=large");
        result.Should().Contain("color=black");
        result.Should().Contain("size=large");
    }

    [Fact]
    public void Canonicalize_SortsQueryParams()
    {
        var result = UrlCanonicalizer.Canonicalize("https://mobile140.com/product?z=1&a=2&m=3");
        result.Should().Be("https://mobile140.com/product?a=2&m=3&z=1");
    }

    [Fact]
    public void Canonicalize_DecodesUrlEncodedPath()
    {
        var result = UrlCanonicalizer.Canonicalize("https://mobile140.com/product%20name");
        result.Should().Be("https://mobile140.com/product name");
    }

    [Fact]
    public void Canonicalize_AddsHttpsPrefix()
    {
        var result = UrlCanonicalizer.Canonicalize("mobile140.com/product");
        result.Should().StartWith("https://");
    }

    [Fact]
    public void Canonicalize_IsDeterministic()
    {
        var url = "https://mobile140.com/Product?utm_source=test&color=Black";

        var result1 = UrlCanonicalizer.Canonicalize(url);
        var result2 = UrlCanonicalizer.Canonicalize(url);
        var result3 = UrlCanonicalizer.Canonicalize(url);

        result1.Should().Be(result2);
        result2.Should().Be(result3);
    }

    #endregion

    #region ExtractSlug Tests

    [Theory]
    [InlineData(null, null)]
    [InlineData("", null)]
    [InlineData("   ", null)]
    public void ExtractSlug_NullOrEmpty_ReturnsNull(string? input, string? expected)
    {
        var result = UrlCanonicalizer.ExtractSlug(input);
        result.Should().Be(expected);
    }

    [Fact]
    public void ExtractSlug_ReturnsLastPathSegment()
    {
        var result = UrlCanonicalizer.ExtractSlug("https://mobile140.com/category/product-name");
        result.Should().Be("product-name");
    }

    [Fact]
    public void ExtractSlug_IgnoresQueryString()
    {
        var result = UrlCanonicalizer.ExtractSlug("https://mobile140.com/product?color=black");
        result.Should().Be("product");
    }

    [Fact]
    public void ExtractSlug_IgnoresFragment()
    {
        var result = UrlCanonicalizer.ExtractSlug("https://mobile140.com/product#section");
        result.Should().Be("product");
    }

    #endregion

    #region ExtractHost Tests

    [Theory]
    [InlineData(null, null)]
    [InlineData("", null)]
    public void ExtractHost_NullOrEmpty_ReturnsNull(string? input, string? expected)
    {
        var result = UrlCanonicalizer.ExtractHost(input);
        result.Should().Be(expected);
    }

    [Fact]
    public void ExtractHost_ReturnsLowercaseHost()
    {
        var result = UrlCanonicalizer.ExtractHost("https://MOBILE140.COM/product");
        result.Should().Be("mobile140.com");
    }

    [Fact]
    public void ExtractHost_WorksWithoutScheme()
    {
        var result = UrlCanonicalizer.ExtractHost("mobile140.com/product");
        result.Should().Be("mobile140.com");
    }

    #endregion

    #region AreEqual Tests

    [Fact]
    public void AreEqual_BothNull_ReturnsTrue()
    {
        UrlCanonicalizer.AreEqual(null, null).Should().BeTrue();
    }

    [Fact]
    public void AreEqual_OneNull_ReturnsFalse()
    {
        UrlCanonicalizer.AreEqual("https://mobile140.com", null).Should().BeFalse();
        UrlCanonicalizer.AreEqual(null, "https://mobile140.com").Should().BeFalse();
    }

    [Fact]
    public void AreEqual_SameUrl_ReturnsTrue()
    {
        var url = "https://mobile140.com/product";
        UrlCanonicalizer.AreEqual(url, url).Should().BeTrue();
    }

    [Fact]
    public void AreEqual_DifferentCase_ReturnsTrue()
    {
        UrlCanonicalizer.AreEqual(
            "https://mobile140.com/Product",
            "https://mobile140.com/product"
        ).Should().BeTrue();
    }

    [Fact]
    public void AreEqual_WithAndWithoutTrailingSlash_ReturnsTrue()
    {
        UrlCanonicalizer.AreEqual(
            "https://mobile140.com/product/",
            "https://mobile140.com/product"
        ).Should().BeTrue();
    }

    [Fact]
    public void AreEqual_DifferentTrackingParams_ReturnsTrue()
    {
        UrlCanonicalizer.AreEqual(
            "https://mobile140.com/product?utm_source=google",
            "https://mobile140.com/product?utm_source=facebook"
        ).Should().BeTrue();
    }

    [Fact]
    public void AreEqual_DifferentPaths_ReturnsFalse()
    {
        UrlCanonicalizer.AreEqual(
            "https://mobile140.com/product1",
            "https://mobile140.com/product2"
        ).Should().BeFalse();
    }

    #endregion

    #region MatchesAny Tests

    [Fact]
    public void MatchesAny_NullPredicted_ReturnsFalse()
    {
        UrlCanonicalizer.MatchesAny(null, new[] { "https://mobile140.com" }).Should().BeFalse();
    }

    [Fact]
    public void MatchesAny_NullGroundTruth_ReturnsFalse()
    {
        UrlCanonicalizer.MatchesAny("https://mobile140.com", null).Should().BeFalse();
    }

    [Fact]
    public void MatchesAny_MatchFound_ReturnsTrue()
    {
        var predicted = "https://mobile140.com/product?utm_source=test";
        var groundTruth = new[]
        {
            "https://other.com/different",
            "https://mobile140.com/product",
            "https://another.com/path"
        };

        UrlCanonicalizer.MatchesAny(predicted, groundTruth).Should().BeTrue();
    }

    [Fact]
    public void MatchesAny_NoMatch_ReturnsFalse()
    {
        var predicted = "https://mobile140.com/product1";
        var groundTruth = new[]
        {
            "https://mobile140.com/product2",
            "https://mobile140.com/product3"
        };

        UrlCanonicalizer.MatchesAny(predicted, groundTruth).Should().BeFalse();
    }

    #endregion

    #region SameSlugs Tests

    [Fact]
    public void SameSlugs_SameSlug_ReturnsTrue()
    {
        UrlCanonicalizer.SameSlugs(
            "https://mobile140.com/category/product-name",
            "https://farnaa.com/products/product-name"
        ).Should().BeTrue();
    }

    [Fact]
    public void SameSlugs_DifferentCase_ReturnsTrue()
    {
        UrlCanonicalizer.SameSlugs(
            "https://mobile140.com/Product-Name",
            "https://farnaa.com/product-name"
        ).Should().BeTrue();
    }

    [Fact]
    public void SameSlugs_DifferentSlug_ReturnsFalse()
    {
        UrlCanonicalizer.SameSlugs(
            "https://mobile140.com/product-1",
            "https://farnaa.com/product-2"
        ).Should().BeFalse();
    }

    #endregion
}
