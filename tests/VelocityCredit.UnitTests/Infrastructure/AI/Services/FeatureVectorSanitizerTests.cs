using FluentAssertions;
using Microsoft.Extensions.Logging.Abstractions;
using VelocityCredit.Infrastructure.AI.Services;
using Xunit;

namespace VelocityCredit.UnitTests.Infrastructure.AI.Services;

[Trait("Category", "Unit")]
[Trait("Feature", "AI")]
[Trait("Component", "Sanitizer")]
public class FeatureVectorSanitizerTests
{
    private readonly FeatureVectorSanitizer _sut;

    public FeatureVectorSanitizerTests()
    {
        _sut = new FeatureVectorSanitizer(NullLogger<FeatureVectorSanitizer>.Instance);
    }

    // ── SanitizeInput ───────────────────────────────────────────────────

    [Fact]
    public void SanitizeInput_Should_ReturnSameValues_When_AllFeaturesAreValid()
    {
        // Arrange
        var features = new[] { 1.0f, 2.5f, -3.7f, 0f };

        // Act
        var result = _sut.SanitizeInput(features, "test_model");

        // Assert
        result.Should().Equal(features);
    }

    [Fact]
    public void SanitizeInput_Should_ReplaceNaN_With_Zero()
    {
        // Arrange
        var features = new[] { 1.0f, float.NaN, 3.0f };

        // Act
        var result = _sut.SanitizeInput(features, "test_model");

        // Assert
        result[1].Should().Be(0f);
    }

    [Fact]
    public void SanitizeInput_Should_ReplacePositiveInfinity_With_FloatMaxValue()
    {
        // Arrange
        var features = new[] { 1.0f, float.PositiveInfinity };

        // Act
        var result = _sut.SanitizeInput(features, "test_model");

        // Assert
        result[1].Should().Be(float.MaxValue);
    }

    [Fact]
    public void SanitizeInput_Should_ReplaceNegativeInfinity_With_FloatMinValue()
    {
        // Arrange
        var features = new[] { float.NegativeInfinity, 2.0f };

        // Act
        var result = _sut.SanitizeInput(features, "test_model");

        // Assert
        result[0].Should().Be(float.MinValue);
    }

    [Fact]
    public void SanitizeInput_Should_ReplaceAllBadValues_When_MultipleBadValuesPresent()
    {
        // Arrange
        var features = new[]
        {
            float.NaN,
            float.PositiveInfinity,
            float.NegativeInfinity,
            42.0f
        };

        // Act
        var result = _sut.SanitizeInput(features, "test_model");

        // Assert
        result[0].Should().Be(0f);
        result[1].Should().Be(float.MaxValue);
        result[2].Should().Be(float.MinValue);
        result[3].Should().Be(42.0f);
    }

    [Fact]
    public void SanitizeInput_Should_ReturnEmptyArray_When_InputIsEmpty()
    {
        // Arrange
        var features = Array.Empty<float>();

        // Act
        var result = _sut.SanitizeInput(features, "test_model");

        // Assert
        result.Should().BeEmpty();
    }

    [Fact]
    public void SanitizeInput_Should_NotModifyOriginalArray()
    {
        // Arrange
        var features = new[] { float.NaN, float.PositiveInfinity, 1.0f };

        // Act
        var result = _sut.SanitizeInput(features, "test_model");

        // Assert — originals must be untouched
        float.IsNaN(features[0]).Should().BeTrue();
        features[1].Should().Be(float.PositiveInfinity);
        features[2].Should().Be(1.0f);

        // The returned array is a different instance
        result.Should().NotBeSameAs(features);
    }

    // ── IsValidOutput ───────────────────────────────────────────────────

    [Fact]
    public void IsValidOutput_Should_ReturnTrue_When_ValueIsNormalFloat()
    {
        _sut.IsValidOutput(42.5f, "test_model").Should().BeTrue();
    }

    [Fact]
    public void IsValidOutput_Should_ReturnFalse_When_ValueIsNaN()
    {
        _sut.IsValidOutput(float.NaN, "test_model").Should().BeFalse();
    }

    [Fact]
    public void IsValidOutput_Should_ReturnFalse_When_ValueIsPositiveInfinity()
    {
        _sut.IsValidOutput(float.PositiveInfinity, "test_model").Should().BeFalse();
    }

    [Fact]
    public void IsValidOutput_Should_ReturnFalse_When_ValueIsNegativeInfinity()
    {
        _sut.IsValidOutput(float.NegativeInfinity, "test_model").Should().BeFalse();
    }

    [Fact]
    public void IsValidOutput_Should_ReturnTrue_When_ValueIsZero()
    {
        _sut.IsValidOutput(0f, "test_model").Should().BeTrue();
    }

    [Fact]
    public void IsValidOutput_Should_ReturnTrue_When_ValueIsNegative()
    {
        _sut.IsValidOutput(-99.9f, "test_model").Should().BeTrue();
    }
}
