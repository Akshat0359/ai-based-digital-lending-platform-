using FluentValidation.TestHelper;
using VelocityCredit.Application.Analytics.Commands;
using VelocityCredit.Application.Analytics.Validators;
using Xunit;

namespace VelocityCredit.UnitTests.Application.Analytics.Validators;

[Trait("Category", "Unit")]
[Trait("Feature", "Validators")]
public class UploadTransactionLogCommandValidatorTests
{
    private readonly UploadTransactionLogCommandValidator _sut = new();

    private static UploadTransactionLogCommand ValidCommand() => new(
        FileName: "statement.csv",
        FileSizeBytes: 1024,
        ContentType: "text/csv",
        FileStream: Stream.Null);

    // ── FileName ──────────────────────────────────────────────────────────────

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void FileName_Empty_HasValidationError(string? name)
    {
        var cmd = ValidCommand() with { FileName = name! };
        _sut.TestValidate(cmd).ShouldHaveValidationErrorFor(x => x.FileName);
    }

    [Theory]
    [InlineData("statement.txt")]
    [InlineData("data.json")]
    [InlineData("statement.docx")]
    public void FileName_UnsupportedExtension_HasValidationError(string name)
    {
        var cmd = ValidCommand() with { FileName = name };
        _sut.TestValidate(cmd).ShouldHaveValidationErrorFor(x => x.FileName);
    }

    [Theory]
    [InlineData("statement.csv")]
    [InlineData("statement.xlsx")]
    [InlineData("statement.xls")]
    [InlineData("statement.pdf")]
    public void FileName_SupportedExtension_NoValidationError(string name)
    {
        var cmd = ValidCommand() with { FileName = name };
        _sut.TestValidate(cmd).ShouldNotHaveValidationErrorFor(x => x.FileName);
    }

    // ── FileSizeBytes ─────────────────────────────────────────────────────────

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    public void FileSizeBytes_ZeroOrNegative_HasValidationError(long size)
    {
        var cmd = ValidCommand() with { FileSizeBytes = size };
        _sut.TestValidate(cmd).ShouldHaveValidationErrorFor(x => x.FileSizeBytes);
    }

    [Fact]
    public void FileSizeBytes_Exceeds10MB_HasValidationError()
    {
        var cmd = ValidCommand() with { FileSizeBytes = 10 * 1024 * 1024 + 1 };
        _sut.TestValidate(cmd).ShouldHaveValidationErrorFor(x => x.FileSizeBytes);
    }

    [Fact]
    public void FileSizeBytes_AtMax10MB_NoValidationError()
    {
        var cmd = ValidCommand() with { FileSizeBytes = 10 * 1024 * 1024 };
        _sut.TestValidate(cmd).ShouldNotHaveValidationErrorFor(x => x.FileSizeBytes);
    }

    [Fact]
    public void FullValidCommand_NoValidationErrors()
    {
        _sut.TestValidate(ValidCommand()).ShouldNotHaveAnyValidationErrors();
    }
}
