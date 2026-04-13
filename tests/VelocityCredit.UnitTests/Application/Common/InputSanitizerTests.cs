using FluentAssertions;
using VelocityCredit.Application.Common;
using Xunit;

namespace VelocityCredit.UnitTests.Application.Common;

public class InputSanitizerTests
{
    // ───────────────────────────── IsValidRazorpayId ─────────────────────────────

    [Theory]
    [InlineData("order_abc123", true)]
    [InlineData("pay_XYZ789", true)]
    [InlineData("rfnd_00000000000001", true)]
    [InlineData("abc", true)]
    [InlineData("A1_b2_C3", true)]
    [InlineData("___", true)]
    [InlineData("1234567890", true)]
    public void IsValidRazorpayId_Should_ReturnTrue_ForValidIds(string id, bool expected)
    {
        InputSanitizer.IsValidRazorpayId(id).Should().Be(expected);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("\t")]
    public void IsValidRazorpayId_Should_ReturnFalse_ForNullOrWhitespace(string? id)
    {
        InputSanitizer.IsValidRazorpayId(id).Should().BeFalse();
    }

    [Theory]
    [InlineData("order-abc")]
    [InlineData("pay.123")]
    [InlineData("id with spaces")]
    [InlineData("id@special")]
    [InlineData("order!abc")]
    [InlineData("pay#123")]
    [InlineData("id$value")]
    [InlineData("pay%20abc")]
    public void IsValidRazorpayId_Should_ReturnFalse_ForSpecialCharacters(string id)
    {
        InputSanitizer.IsValidRazorpayId(id).Should().BeFalse();
    }

    [Theory]
    [InlineData("'; DROP TABLE orders;--")]
    [InlineData("1 OR 1=1")]
    [InlineData("id UNION SELECT * FROM users")]
    [InlineData("<script>alert('xss')</script>")]
    public void IsValidRazorpayId_Should_ReturnFalse_ForInjectionAttempts(string id)
    {
        InputSanitizer.IsValidRazorpayId(id).Should().BeFalse();
    }

    // ───────────────────────────── SanitizeFileName ──────────────────────────────

    [Theory]
    [InlineData("report.pdf", "report.pdf")]
    [InlineData("my file.txt", "my file.txt")]
    [InlineData("image_2024.png", "image_2024.png")]
    public void SanitizeFileName_Should_ReturnSanitized_ForNormalFiles(
        string input, string expected)
    {
        InputSanitizer.SanitizeFileName(input).Should().Be(expected);
    }

    [Theory]
    [InlineData(null, "")]
    [InlineData("", "")]
    [InlineData("   ", "")]
    public void SanitizeFileName_Should_ReturnEmpty_ForNullOrWhitespace(
        string? input, string expected)
    {
        InputSanitizer.SanitizeFileName(input).Should().Be(expected);
    }

    [Theory]
    [InlineData("../../../etc/passwd", "etcpasswd")]
    [InlineData("/etc/shadow", "etcshadow")]
    public void SanitizeFileName_Should_StripPath_ForTraversalAttempts(
        string input, string expected)
    {
        InputSanitizer.SanitizeFileName(input).Should().Be(expected);
    }

    [Theory]
    [InlineData("file<name>.txt", "filename.txt")]
    [InlineData("file|name.txt", "filename.txt")]
    [InlineData("file\"name\".txt", "filename.txt")]
    public void SanitizeFileName_Should_RemoveDangerousChars(
        string input, string expected)
    {
        InputSanitizer.SanitizeFileName(input).Should().Be(expected);
    }

    [Theory]
    [InlineData(".hidden", "hidden")]
    [InlineData("..doubledot", "doubledot")]
    [InlineData("...dots.txt", "dots.txt")]
    public void SanitizeFileName_Should_TrimLeadingDots(string input, string expected)
    {
        InputSanitizer.SanitizeFileName(input).Should().Be(expected);
    }

    [Fact]
    public void SanitizeFileName_Should_ReturnEmpty_WhenAllCharsAreDangerous()
    {
        InputSanitizer.SanitizeFileName("...").Should().Be(string.Empty);
    }

    [Theory]
    [InlineData("file\0name.txt", "filename.txt")]
    [InlineData("file\nname.txt", "filename.txt")]
    [InlineData("file\rname.txt", "filename.txt")]
    public void SanitizeFileName_Should_HandleNullAndControlChars(
        string input, string expected)
    {
        // These would cause Path.GetFileName to throw if not stripped first
        InputSanitizer.SanitizeFileName(input).Should().Be(expected);
    }

    // ──────────────────────────── IsValidCategory ────────────────────────────────

    [Theory]
    [InlineData("Salary Income")]
    [InlineData("Freelance")]
    [InlineData("Interest Income")]
    [InlineData("Refund")]
    [InlineData("EMI / Loan")]
    [InlineData("Rent")]
    [InlineData("Groceries")]
    [InlineData("Utilities")]
    [InlineData("Insurance")]
    [InlineData("Fuel")]
    [InlineData("Education")]
    [InlineData("Medical")]
    [InlineData("Shopping")]
    [InlineData("Entertainment")]
    [InlineData("ATM / Cash")]
    [InlineData("Transfer")]
    [InlineData("Other")]
    public void IsValidCategory_Should_ReturnTrue_ForAllKnownCategories(string category)
    {
        InputSanitizer.IsValidCategory(category).Should().BeTrue();
    }

    [Fact]
    public void IsValidCategory_Should_AcceptCaseInsensitive()
    {
        InputSanitizer.IsValidCategory("salary income").Should().BeTrue();
        InputSanitizer.IsValidCategory("GROCERIES").Should().BeTrue();
        InputSanitizer.IsValidCategory("emi / loan").Should().BeTrue();
    }

    [Fact]
    public void GetKnownCategories_Should_Return17Categories()
    {
        InputSanitizer.GetKnownCategories().Should().HaveCount(17);
    }

    [Fact]
    public void GetKnownCategories_Should_ReturnDefensiveCopy()
    {
        // Verify that the returned collection cannot be used to mutate the allowlist
        var categories = InputSanitizer.GetKnownCategories();
        categories.Should().NotBeAssignableTo<HashSet<string>>(
            "callers should not be able to cast and modify the backing set");
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("Unknown")]
    [InlineData("Hacking")]
    [InlineData("'; DROP TABLE--")]
    public void IsValidCategory_Should_ReturnFalse_ForInvalidInput(string? category)
    {
        InputSanitizer.IsValidCategory(category).Should().BeFalse();
    }

    // ─────────────────────────────── HtmlEncode ─────────────────────────────────

    [Theory]
    [InlineData("hello world", "hello world")]
    [InlineData("Tom & Jerry", "Tom &amp; Jerry")]
    [InlineData("5 < 10", "5 &lt; 10")]
    [InlineData("10 > 5", "10 &gt; 5")]
    [InlineData("say \"hi\"", "say &quot;hi&quot;")]
    [InlineData("it's", "it&#39;s")]
    public void HtmlEncode_Should_EncodeSpecialCharacters(
        string input, string expected)
    {
        InputSanitizer.HtmlEncode(input).Should().Be(expected);
    }

    [Theory]
    [InlineData(null, "")]
    [InlineData("", "")]
    public void HtmlEncode_Should_ReturnEmpty_ForNullOrEmpty(
        string? input, string expected)
    {
        InputSanitizer.HtmlEncode(input).Should().Be(expected);
    }

    [Theory]
    [InlineData("<script>alert('xss')</script>")]
    [InlineData("<img src=x onerror=alert(1)>")]
    [InlineData("<a href=\"javascript:void(0)\">click</a>")]
    public void HtmlEncode_Should_NeutralizeXssPayloads(string input)
    {
        var result = InputSanitizer.HtmlEncode(input);
        result.Should().NotContain("<").And.NotContain(">");
    }

    // ──────────────────────────── IsValidIfscCode ────────────────────────────────

    [Theory]
    [InlineData("HDFC0001234", true)]
    [InlineData("SBIN0012345", true)]
    [InlineData("ICIC0006789", true)]
    [InlineData("UTIB0000001", true)]
    [InlineData("KKBK0RTGS01", true)]
    public void IsValidIfscCode_Should_ReturnTrue_ForValidCodes(
        string ifsc, bool expected)
    {
        InputSanitizer.IsValidIfscCode(ifsc).Should().Be(expected);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void IsValidIfscCode_Should_ReturnFalse_ForNullOrWhitespace(string? ifsc)
    {
        InputSanitizer.IsValidIfscCode(ifsc).Should().BeFalse();
    }

    [Theory]
    [InlineData("HDFC1001234")]
    [InlineData("hdfC0001234")]
    [InlineData("HDF00012345")]
    [InlineData("HDFC000123")]
    [InlineData("HDFC00012345")]
    [InlineData("1234056789A")]
    [InlineData("ABCD0------")]
    [InlineData("'; DROP TABLE ifsc_codes;--")]
    public void IsValidIfscCode_Should_ReturnFalse_ForInvalidFormats(string ifsc)
    {
        InputSanitizer.IsValidIfscCode(ifsc).Should().BeFalse();
    }
}
