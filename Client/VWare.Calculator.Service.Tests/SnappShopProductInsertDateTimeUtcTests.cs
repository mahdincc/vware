using System;
using Domains;
using FluentAssertions;
using Xunit;

namespace VWare.Calculator.Service.Tests;

/// <summary>
/// Tests for SnappShopProduct.InsertDateTimeUtc property.
/// Verifies that new SnappShopProduct records use UTC for InsertDateTimeUtc.
/// </summary>
public class SnappShopProductInsertDateTimeUtcTests
{
    [Fact]
    public void NewSnappShopProduct_InsertDateTimeUtc_ShouldBeUtc()
    {
        // Arrange & Act
        var beforeUtc = DateTime.UtcNow;
        var product = new SnappShopProduct();
        var afterUtc = DateTime.UtcNow;

        // Assert - InsertDateTimeUtc should be set to UTC
        product.InsertDateTimeUtc.Should().BeOnOrAfter(beforeUtc);
        product.InsertDateTimeUtc.Should().BeOnOrBefore(afterUtc);
        product.InsertDateTimeUtc.Kind.Should().Be(DateTimeKind.Utc);
    }

    [Fact]
    public void NewSnappShopProduct_InsertDateTimeUtc_ShouldMatchLegacyInsertDateTime()
    {
        // Arrange & Act
        var product = new SnappShopProduct();

        // Assert - Both properties should have the same value during migration period
#pragma warning disable CS0618 // Type or member is obsolete
        product.InsertDateTimeUtc.Should().Be(product.InsertDateTime);
#pragma warning restore CS0618
    }

    [Fact]
    public void InsertDateTime_ShouldBeMarkedObsolete()
    {
        // This test verifies that InsertDateTime has the Obsolete attribute
        var propertyInfo = typeof(SnappShopProduct).GetProperty("InsertDateTime");

        propertyInfo.Should().NotBeNull();

        var obsoleteAttr = Attribute.GetCustomAttribute(propertyInfo!, typeof(ObsoleteAttribute));
        obsoleteAttr.Should().NotBeNull("InsertDateTime should be marked as Obsolete");
    }

    [Fact]
    public void InsertDateTimeUtc_ShouldNotBeMarkedObsolete()
    {
        // This test verifies that InsertDateTimeUtc is NOT marked obsolete
        var propertyInfo = typeof(SnappShopProduct).GetProperty("InsertDateTimeUtc");

        propertyInfo.Should().NotBeNull();

        var obsoleteAttr = Attribute.GetCustomAttribute(propertyInfo!, typeof(ObsoleteAttribute));
        obsoleteAttr.Should().BeNull("InsertDateTimeUtc should NOT be marked as Obsolete");
    }
}
