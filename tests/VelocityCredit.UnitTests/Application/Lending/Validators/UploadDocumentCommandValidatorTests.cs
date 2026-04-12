using FluentValidation.TestHelper;
using VelocityCredit.Application.Lending.Commands.Document;
using VelocityCredit.Application.Lending.Validators;
using VelocityCredit.Domain.Enums;
using Xunit;

namespace VelocityCredit.UnitTests.Application.Lending.Validators;

[Trait("Category", "Unit")]
[Trait("Feature", "Validators")]
public class UploadDocumentCommandValidatorTests
{
    private readonly UploadDocumentCommandValidator _sut = new();

    private static UploadDocumentCommand ValidCommand() => new(
        OwnerId: Guid.NewGuid(),
        OwnerType: DocumentOwnerType.Borrower,
        DocumentType: DocumentType.Aadhaar,
        FileName: "aadhaar.pdf",
        ContentType: "application/pdf",
        FileSizeBytes: 100_000,
        FileStream: new MemoryStream(new byte[100_000]));

    // ── OwnerId ───────────────────────────────────────────────────────────────

    [Fact]
    public void OwnerId_Empty_HasValidationError()
    {
        var cmd = ValidCommand() with { OwnerId = Guid.Empty };
        _sut.TestValidate(cmd).ShouldHaveValidationErrorFor(x => x.OwnerId);
    }

    [Fact]
    public void OwnerId_Valid_NoValidationError()
    {
        _sut.TestValidate(ValidCommand()).ShouldNotHaveValidationErrorFor(x => x.OwnerId);
    }

    // ── FileName ──────────────────────────────────────────────────────────────

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void FileName_NullOrWhiteSpace_HasValidationError(string? fileName)
    {
        var cmd = ValidCommand() with { FileName = fileName! };
        _sut.TestValidate(cmd).ShouldHaveValidationErrorFor(x => x.FileName);
    }

    [Fact]
    public void FileName_ExceedsMaxLength_HasValidationError()
    {
        var cmd = ValidCommand() with { FileName = new string('f', 256) };
        _sut.TestValidate(cmd).ShouldHaveValidationErrorFor(x => x.FileName);
    }

    [Fact]
    public void FileName_AtMaxLength_NoValidationError()
    {
        var cmd = ValidCommand() with { FileName = new string('f', 255) };
        _sut.TestValidate(cmd).ShouldNotHaveValidationErrorFor(x => x.FileName);
    }

    // ── ContentType ───────────────────────────────────────────────────────────

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    public void ContentType_NullOrEmpty_HasValidationError(string? contentType)
    {
        var cmd = ValidCommand() with { ContentType = contentType! };
        _sut.TestValidate(cmd).ShouldHaveValidationErrorFor(x => x.ContentType);
    }

    [Theory]
    [InlineData("application/octet-stream")]
    [InlineData("text/plain")]
    [InlineData("image/gif")]
    [InlineData("video/mp4")]
    [InlineData("application/zip")]
    public void ContentType_Disallowed_HasValidationError(string contentType)
    {
        var cmd = ValidCommand() with { ContentType = contentType };
        _sut.TestValidate(cmd).ShouldHaveValidationErrorFor(x => x.ContentType);
    }

    [Theory]
    [InlineData("application/pdf")]
    [InlineData("image/jpeg")]
    [InlineData("image/png")]
    public void ContentType_Allowed_NoValidationError(string contentType)
    {
        var cmd = ValidCommand() with { ContentType = contentType };
        _sut.TestValidate(cmd).ShouldNotHaveValidationErrorFor(x => x.ContentType);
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
    public void FileSizeBytes_ExceedsMaximum_HasValidationError()
    {
        var cmd = ValidCommand() with { FileSizeBytes = 5 * 1024 * 1024 + 1 };
        _sut.TestValidate(cmd).ShouldHaveValidationErrorFor(x => x.FileSizeBytes);
    }

    [Fact]
    public void FileSizeBytes_AtMaximum_NoValidationError()
    {
        var cmd = ValidCommand() with { FileSizeBytes = 5 * 1024 * 1024 };
        _sut.TestValidate(cmd).ShouldNotHaveValidationErrorFor(x => x.FileSizeBytes);
    }

    [Fact]
    public void FileSizeBytes_SmallFile_NoValidationError()
    {
        var cmd = ValidCommand() with { FileSizeBytes = 1024 };
        _sut.TestValidate(cmd).ShouldNotHaveValidationErrorFor(x => x.FileSizeBytes);
    }

    // ── FileStream ────────────────────────────────────────────────────────────

    [Fact]
    public void FileStream_Null_HasValidationError()
    {
        var cmd = ValidCommand() with { FileStream = null! };
        _sut.TestValidate(cmd).ShouldHaveValidationErrorFor(x => x.FileStream);
    }

    [Fact]
    public void FileStream_Valid_NoValidationError()
    {
        _sut.TestValidate(ValidCommand()).ShouldNotHaveValidationErrorFor(x => x.FileStream);
    }

    // ── Full valid command ────────────────────────────────────────────────────

    [Fact]
    public void FullValidCommand_NoValidationErrors()
    {
        _sut.TestValidate(ValidCommand()).ShouldNotHaveAnyValidationErrors();
    }
}
