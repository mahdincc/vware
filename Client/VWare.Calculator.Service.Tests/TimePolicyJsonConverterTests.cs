using System;
using System.Text.Json;
using Domains.Infrastructure.Json;
using FluentAssertions;
using Xunit;

namespace VWare.Calculator.Service.Tests;

/// <summary>
/// Tests for time policy JSON converters.
/// Validates proper UTC handling in JSON serialization/deserialization.
/// </summary>
public class TimePolicyJsonConverterTests
{
    #region StrictUtcDateTimeConverter

    [Fact]
    public void DateTime_Serializes_WithZSuffix()
    {
        // Arrange
        var dt = DateTime.SpecifyKind(new DateTime(2024, 1, 15, 10, 30, 0), DateTimeKind.Utc);
        var wrapper = new DateTimeWrapper { Value = dt };

        // Act
        var json = JsonSerializer.Serialize(wrapper, TimePolicyJsonOptions.Strict);

        // Assert
        json.Should().Contain("2024-01-15T10:30:00");
        json.Should().Contain("Z");
    }

    [Fact]
    public void DateTime_Deserializes_FromZSuffix()
    {
        // Arrange
        var json = """{"value":"2024-01-15T10:30:00Z"}""";

        // Act
        var wrapper = JsonSerializer.Deserialize<DateTimeWrapper>(json, TimePolicyJsonOptions.Strict);

        // Assert
        wrapper.Should().NotBeNull();
        wrapper!.Value.Kind.Should().Be(DateTimeKind.Utc);
        wrapper.Value.Hour.Should().Be(10);
    }

    [Fact]
    public void DateTime_Deserializes_FromOffset_ConvertsToUtc()
    {
        // Arrange - Tehran time (+03:30)
        var json = """{"value":"2024-01-15T14:00:00+03:30"}""";

        // Act
        var wrapper = JsonSerializer.Deserialize<DateTimeWrapper>(json, TimePolicyJsonOptions.Strict);

        // Assert - Should be converted to UTC
        wrapper.Should().NotBeNull();
        wrapper!.Value.Kind.Should().Be(DateTimeKind.Utc);
        wrapper.Value.Hour.Should().Be(10); // 14:00 +03:30 = 10:30 UTC
        wrapper.Value.Minute.Should().Be(30);
    }

    [Fact]
    public void DateTime_Serialization_Throws_ForUnspecifiedKind()
    {
        // Arrange
        var dt = new DateTime(2024, 1, 15, 10, 30, 0); // Unspecified Kind
        var wrapper = new DateTimeWrapper { Value = dt };

        // Act & Assert
        var action = () => JsonSerializer.Serialize(wrapper, TimePolicyJsonOptions.Strict);
        action.Should().Throw<JsonException>()
            .WithMessage("*Cannot serialize DateTime with Kind=Unspecified*");
    }

    [Fact]
    public void DateTime_Deserialization_Throws_ForNoOffset()
    {
        // Arrange - No timezone info
        var json = """{"value":"2024-01-15T10:30:00"}""";

        // Act & Assert
        var action = () => JsonSerializer.Deserialize<DateTimeWrapper>(json, TimePolicyJsonOptions.Strict);
        action.Should().Throw<JsonException>()
            .WithMessage("*Kind=Unspecified*");
    }

    #endregion

    #region StrictUtcDateTimeOffsetConverter

    [Fact]
    public void DateTimeOffset_Serializes_WithOffset()
    {
        // Arrange
        var dto = new DateTimeOffset(2024, 1, 15, 10, 30, 0, TimeSpan.Zero);
        var wrapper = new DateTimeOffsetWrapper { Value = dto };

        // Act
        var json = JsonSerializer.Serialize(wrapper, TimePolicyJsonOptions.Strict);

        // Assert
        json.Should().Contain("2024-01-15T10:30:00");
        // Note: JSON may escape '+' as '\u002B', so check for '00:00' which is present in both cases
        json.Should().Contain("00:00");
    }

    [Fact]
    public void DateTimeOffset_Deserializes_FromZSuffix()
    {
        // Arrange
        var json = """{"value":"2024-01-15T10:30:00Z"}""";

        // Act
        var wrapper = JsonSerializer.Deserialize<DateTimeOffsetWrapper>(json, TimePolicyJsonOptions.Strict);

        // Assert
        wrapper.Should().NotBeNull();
        wrapper!.Value.Offset.Should().Be(TimeSpan.Zero);
        wrapper.Value.Hour.Should().Be(10);
    }

    [Fact]
    public void DateTimeOffset_Deserializes_FromOffset_ConvertsToUtc()
    {
        // Arrange - Tehran time (+03:30)
        var json = """{"value":"2024-01-15T14:00:00+03:30"}""";

        // Act
        var wrapper = JsonSerializer.Deserialize<DateTimeOffsetWrapper>(json, TimePolicyJsonOptions.Strict);

        // Assert - Should be normalized to UTC
        wrapper.Should().NotBeNull();
        wrapper!.Value.Offset.Should().Be(TimeSpan.Zero);
        wrapper.Value.Hour.Should().Be(10); // 14:00 +03:30 = 10:30 UTC
        wrapper.Value.Minute.Should().Be(30);
    }

    [Fact]
    public void DateTimeOffset_Strict_Throws_ForNoOffset()
    {
        // Arrange - No timezone info
        var json = """{"value":"2024-01-15T10:30:00"}""";

        // Act & Assert
        var action = () => JsonSerializer.Deserialize<DateTimeOffsetWrapper>(json, TimePolicyJsonOptions.Strict);
        action.Should().Throw<JsonException>()
            .WithMessage("*lacks explicit timezone offset*");
    }

    [Fact]
    public void DateTimeOffset_Lenient_AcceptsNoOffset()
    {
        // Arrange - No timezone info, lenient mode
        var json = """{"value":"2024-01-15T10:30:00"}""";

        // Act - Should NOT throw in lenient mode
        var wrapper = JsonSerializer.Deserialize<DateTimeOffsetWrapper>(json, TimePolicyJsonOptions.Lenient);

        // Assert
        wrapper.Should().NotBeNull();
    }

    #endregion

    #region Nullable Types

    [Fact]
    public void NullableDateTime_Serializes_Null()
    {
        // Arrange
        var wrapper = new NullableDateTimeWrapper { Value = null };

        // Act
        var json = JsonSerializer.Serialize(wrapper, TimePolicyJsonOptions.Strict);

        // Assert
        json.Should().NotContain("value");  // null is omitted due to WhenWritingNull
    }

    [Fact]
    public void NullableDateTime_Deserializes_Null()
    {
        // Arrange
        var json = """{"value":null}""";

        // Act
        var wrapper = JsonSerializer.Deserialize<NullableDateTimeWrapper>(json, TimePolicyJsonOptions.Strict);

        // Assert
        wrapper.Should().NotBeNull();
        wrapper!.Value.Should().BeNull();
    }

    [Fact]
    public void NullableDateTimeOffset_Serializes_Null()
    {
        // Arrange
        var wrapper = new NullableDateTimeOffsetWrapper { Value = null };

        // Act
        var json = JsonSerializer.Serialize(wrapper, TimePolicyJsonOptions.Strict);

        // Assert
        json.Should().NotContain("value");  // null is omitted due to WhenWritingNull
    }

    [Fact]
    public void NullableDateTimeOffset_Deserializes_Null()
    {
        // Arrange
        var json = """{"value":null}""";

        // Act
        var wrapper = JsonSerializer.Deserialize<NullableDateTimeOffsetWrapper>(json, TimePolicyJsonOptions.Strict);

        // Assert
        wrapper.Should().NotBeNull();
        wrapper!.Value.Should().BeNull();
    }

    #endregion

    #region Round-trip Tests

    [Fact]
    public void DateTime_RoundTrip_PreservesValue()
    {
        // Arrange
        var original = DateTime.SpecifyKind(new DateTime(2024, 1, 15, 10, 30, 45, 123), DateTimeKind.Utc);
        var wrapper = new DateTimeWrapper { Value = original };

        // Act
        var json = JsonSerializer.Serialize(wrapper, TimePolicyJsonOptions.Strict);
        var deserialized = JsonSerializer.Deserialize<DateTimeWrapper>(json, TimePolicyJsonOptions.Strict);

        // Assert
        deserialized.Should().NotBeNull();
        deserialized!.Value.Should().BeCloseTo(original, TimeSpan.FromMilliseconds(1));
        deserialized.Value.Kind.Should().Be(DateTimeKind.Utc);
    }

    [Fact]
    public void DateTimeOffset_RoundTrip_PreservesUtc()
    {
        // Arrange
        var original = new DateTimeOffset(2024, 1, 15, 10, 30, 45, 123, TimeSpan.Zero);
        var wrapper = new DateTimeOffsetWrapper { Value = original };

        // Act
        var json = JsonSerializer.Serialize(wrapper, TimePolicyJsonOptions.Strict);
        var deserialized = JsonSerializer.Deserialize<DateTimeOffsetWrapper>(json, TimePolicyJsonOptions.Strict);

        // Assert
        deserialized.Should().NotBeNull();
        deserialized!.Value.Should().BeCloseTo(original, TimeSpan.FromMilliseconds(1));
        deserialized.Value.Offset.Should().Be(TimeSpan.Zero);
    }

    #endregion

    #region Test Wrapper Classes

    private class DateTimeWrapper
    {
        public DateTime Value { get; set; }
    }

    private class DateTimeOffsetWrapper
    {
        public DateTimeOffset Value { get; set; }
    }

    private class NullableDateTimeWrapper
    {
        public DateTime? Value { get; set; }
    }

    private class NullableDateTimeOffsetWrapper
    {
        public DateTimeOffset? Value { get; set; }
    }

    #endregion
}
