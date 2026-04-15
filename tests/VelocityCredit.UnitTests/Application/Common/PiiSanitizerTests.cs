using FluentAssertions;
using VelocityCredit.Application.Common;
using Xunit;

namespace VelocityCredit.UnitTests.Application.Common;

[Trait("Category", "Unit")]
[Trait("Feature", "Security")]
public class PiiSanitizerTests
{
    private const string RedactedAadhaar = "[REDACTED_AADHAAR]";
    private const string RedactedPan = "[REDACTED_PAN]";

    // ──────────────────────────────────────────────
    //  RedactAadhaar
    // ──────────────────────────────────────────────

    [Fact]
    public void RedactAadhaar_Should_ReturnEmptyString_When_InputIsNull()
    {
        // Act
        var result = PiiSanitizer.RedactAadhaar(null);

        // Assert
        result.Should().BeEmpty();
    }

    [Fact]
    public void RedactAadhaar_Should_ReturnEmptyString_When_InputIsEmpty()
    {
        // Act
        var result = PiiSanitizer.RedactAadhaar(string.Empty);

        // Assert
        result.Should().BeEmpty();
    }

    [Fact]
    public void RedactAadhaar_Should_ReturnUnchangedText_When_NoAadhaarPresent()
    {
        // Arrange
        const string input = "This is a normal text without any sensitive data.";

        // Act
        var result = PiiSanitizer.RedactAadhaar(input);

        // Assert
        result.Should().Be(input);
    }

    [Fact]
    public void RedactAadhaar_Should_Redact_When_AadhaarHasSpaces()
    {
        // Arrange
        const string input = "Aadhaar: 2345 6789 0123";

        // Act
        var result = PiiSanitizer.RedactAadhaar(input);

        // Assert
        result.Should().Be($"Aadhaar: {RedactedAadhaar}");
    }

    [Fact]
    public void RedactAadhaar_Should_Redact_When_AadhaarHasHyphens()
    {
        // Arrange
        const string input = "Aadhaar: 2345-6789-0123";

        // Act
        var result = PiiSanitizer.RedactAadhaar(input);

        // Assert
        result.Should().Be($"Aadhaar: {RedactedAadhaar}");
    }

    [Fact]
    public void RedactAadhaar_Should_Redact_When_AadhaarHasNoSeparators()
    {
        // Arrange
        const string input = "Aadhaar: 234567890123";

        // Act
        var result = PiiSanitizer.RedactAadhaar(input);

        // Assert
        result.Should().Be($"Aadhaar: {RedactedAadhaar}");
    }

    [Theory]
    [InlineData("0345 6789 0123")]
    [InlineData("1345-6789-0123")]
    public void RedactAadhaar_Should_NotMatch_When_AadhaarStartsWithZeroOrOne(string aadhaar)
    {
        // Arrange
        var input = $"Number: {aadhaar}";

        // Act
        var result = PiiSanitizer.RedactAadhaar(input);

        // Assert
        result.Should().Be(input);
    }

    [Fact]
    public void RedactAadhaar_Should_RedactAll_When_MultipleAadhaarsPresent()
    {
        // Arrange
        const string input = "Primary: 2345 6789 0123, Secondary: 9876-5432-1098";

        // Act
        var result = PiiSanitizer.RedactAadhaar(input);

        // Assert
        result.Should().Be($"Primary: {RedactedAadhaar}, Secondary: {RedactedAadhaar}");
    }

    [Fact]
    public void RedactAadhaar_Should_RedactOnly_When_AadhaarEmbeddedInText()
    {
        // Arrange
        const string input = "Please verify 234567890123 for KYC.";

        // Act
        var result = PiiSanitizer.RedactAadhaar(input);

        // Assert
        result.Should().Be($"Please verify {RedactedAadhaar} for KYC.");
    }

    // ──────────────────────────────────────────────
    //  RedactPan
    // ──────────────────────────────────────────────

    [Fact]
    public void RedactPan_Should_ReturnEmptyString_When_InputIsNull()
    {
        // Act
        var result = PiiSanitizer.RedactPan(null);

        // Assert
        result.Should().BeEmpty();
    }

    [Fact]
    public void RedactPan_Should_Redact_When_ValidPanPresent()
    {
        // Arrange
        const string input = "PAN: ABCPD1234E";

        // Act
        var result = PiiSanitizer.RedactPan(input);

        // Assert
        result.Should().Be($"PAN: {RedactedPan}");
    }

    [Theory]
    [InlineData("ABCXD1234E")]
    [InlineData("ABCMD1234E")]
    [InlineData("ABCZD1234E")]
    public void RedactPan_Should_NotMatch_When_FourthCharacterIsInvalid(string invalidPan)
    {
        // Arrange — 4th char must be one of P, C, H, A, B, G, J, L, F, T
        var input = $"PAN: {invalidPan}";

        // Act
        var result = PiiSanitizer.RedactPan(input);

        // Assert
        result.Should().Be(input);
    }

    [Fact]
    public void RedactPan_Should_NotMatch_When_PanIsLowercase()
    {
        // Arrange
        const string input = "PAN: abcpd1234e";

        // Act
        var result = PiiSanitizer.RedactPan(input);

        // Assert
        result.Should().Be(input);
    }

    [Fact]
    public void RedactPan_Should_RedactAll_When_MultiplePansPresent()
    {
        // Arrange
        const string input = "Applicant: ABCPD1234E, Co-applicant: XYZHA5678B";

        // Act
        var result = PiiSanitizer.RedactPan(input);

        // Assert
        result.Should().Be($"Applicant: {RedactedPan}, Co-applicant: {RedactedPan}");
    }

    // ──────────────────────────────────────────────
    //  SanitizeAll
    // ──────────────────────────────────────────────

    [Fact]
    public void SanitizeAll_Should_RedactBoth_When_AadhaarAndPanPresent()
    {
        // Arrange
        const string input = "Aadhaar: 2345 6789 0123, PAN: ABCPD1234E";

        // Act
        var result = PiiSanitizer.SanitizeAll(input);

        // Assert
        result.Should().Be($"Aadhaar: {RedactedAadhaar}, PAN: {RedactedPan}");
    }

    [Fact]
    public void SanitizeAll_Should_ReturnUnchangedText_When_NoPiiPresent()
    {
        // Arrange
        const string input = "No sensitive information here.";

        // Act
        var result = PiiSanitizer.SanitizeAll(input);

        // Assert
        result.Should().Be(input);
    }

    // ──────────────────────────────────────────────
    //  ContainsPii
    // ──────────────────────────────────────────────

    [Fact]
    public void ContainsPii_Should_ReturnFalse_When_InputIsNull()
    {
        // Act
        var result = PiiSanitizer.ContainsPii(null);

        // Assert
        result.Should().BeFalse();
    }

    [Fact]
    public void ContainsPii_Should_ReturnFalse_When_NoPiiPresent()
    {
        // Act
        var result = PiiSanitizer.ContainsPii("Just a regular sentence.");

        // Assert
        result.Should().BeFalse();
    }

    [Fact]
    public void ContainsPii_Should_ReturnTrue_When_AadhaarPresent()
    {
        // Act
        var result = PiiSanitizer.ContainsPii("Aadhaar is 2345 6789 0123");

        // Assert
        result.Should().BeTrue();
    }

    [Fact]
    public void ContainsPii_Should_ReturnTrue_When_PanPresent()
    {
        // Act
        var result = PiiSanitizer.ContainsPii("PAN is ABCPD1234E");

        // Assert
        result.Should().BeTrue();
    }

    [Fact]
    public void ContainsPii_Should_ReturnTrue_When_BothAadhaarAndPanPresent()
    {
        // Act
        var result = PiiSanitizer.ContainsPii("Aadhaar 234567890123 PAN XYZHA5678B");

        // Assert
        result.Should().BeTrue();
    }
}
