using FluentAssertions;
using MediatR;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Logging;
using Moq;
using VelocityCredit.Api.Controllers;
using Xunit;
using VelocityCredit.Application.Common;
using VelocityCredit.Application.Lending.Commands.Document;
using VelocityCredit.Contracts.Common;
using VelocityCredit.Contracts.Lending;
using VelocityCredit.Domain.Enums;

namespace VelocityCredit.UnitTests.Api.Controllers;

/// <summary>
/// Unit tests for <see cref="DocumentsController"/>.
/// Covers the Upload endpoint: null file → 400, size > 5 MB → 413,
/// "not allowed" error → 415, generic error → 400, success → 201.
/// </summary>
public sealed class DocumentsControllerTests
{
    private const long MaxFileSizeBytes = 5 * 1024 * 1024; // 5 MB

    private readonly Mock<IMediator> _mediator = new();
    private readonly Mock<ILogger<DocumentsController>> _logger = new();
    private readonly DocumentsController _sut;

    public DocumentsControllerTests()
    {
        _sut = new DocumentsController(_mediator.Object, _logger.Object);
    }

    // ── Upload: pre-mediator guards ───────────────────────────────────────────

    [Fact]
    public async Task Upload_WhenFileIsNull_Returns400WithoutCallingMediator()
    {
        var result = await _sut.Upload(
            null!, Guid.NewGuid(), DocumentOwnerType.Borrower,
            DocumentType.Aadhaar, CancellationToken.None);

        var bad = result.Should().BeOfType<BadRequestObjectResult>().Subject;
        bad.StatusCode.Should().Be(400);
        _mediator.Verify(m => m.Send(It.IsAny<UploadDocumentCommand>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task Upload_WhenFileIsEmpty_Returns400WithoutCallingMediator()
    {
        var file = BuildFileMock(length: 0);

        var result = await _sut.Upload(
            file.Object, Guid.NewGuid(), DocumentOwnerType.Borrower,
            DocumentType.Aadhaar, CancellationToken.None);

        result.Should().BeOfType<BadRequestObjectResult>().Which.StatusCode.Should().Be(400);
        _mediator.Verify(m => m.Send(It.IsAny<UploadDocumentCommand>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task Upload_WhenFileSizeExceeds5MB_Returns413WithoutCallingMediator()
    {
        var file = BuildFileMock(length: MaxFileSizeBytes + 1);

        var result = await _sut.Upload(
            file.Object, Guid.NewGuid(), DocumentOwnerType.Borrower,
            DocumentType.Aadhaar, CancellationToken.None);

        var statusResult = result.Should().BeOfType<ObjectResult>().Subject;
        statusResult.StatusCode.Should().Be(StatusCodes.Status413PayloadTooLarge);
        _mediator.Verify(m => m.Send(It.IsAny<UploadDocumentCommand>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task Upload_WhenFileSizeExactly5MB_DoesNotReturn413()
    {
        // Exactly at the limit is allowed (> not >=)
        var file = BuildFileMock(length: MaxFileSizeBytes);
        _mediator.Setup(m => m.Send(It.IsAny<UploadDocumentCommand>(), It.IsAny<CancellationToken>()))
                 .ReturnsAsync(Result<DocumentDto>.Success(new DocumentDto { Id = Guid.NewGuid() }));

        var result = await _sut.Upload(
            file.Object, Guid.NewGuid(), DocumentOwnerType.Borrower,
            DocumentType.Aadhaar, CancellationToken.None);

        // Should succeed (201) — not a 413
        var objectResult = result.Should().BeOfType<ObjectResult>().Subject;
        objectResult.StatusCode.Should().NotBe(413, because: "exact 5 MB should not trigger 413");
    }

    // ── Upload: mediator-driven status codes ──────────────────────────────────

    [Fact]
    public async Task Upload_WhenSucceeds_Returns201WithDocumentDto()
    {
        var doc = new DocumentDto { Id = Guid.NewGuid(), FileName = "aadhaar.pdf" };
        _mediator.Setup(m => m.Send(It.IsAny<UploadDocumentCommand>(), It.IsAny<CancellationToken>()))
                 .ReturnsAsync(Result<DocumentDto>.Success(doc));

        var file = BuildFileMock(length: 1024, fileName: "aadhaar.pdf", contentType: "application/pdf");

        var result = await _sut.Upload(
            file.Object, Guid.NewGuid(), DocumentOwnerType.Borrower,
            DocumentType.Aadhaar, CancellationToken.None);

        var statusResult = result.Should().BeOfType<ObjectResult>().Subject;
        statusResult.StatusCode.Should().Be(StatusCodes.Status201Created);
        var body = statusResult.Value.Should().BeOfType<ApiResponse<DocumentDto>>().Subject;
        body.Data.Should().Be(doc);
        body.Success.Should().BeTrue();
    }

    [Theory]
    [InlineData("File type not allowed")]
    [InlineData("Content type NOT ALLOWED for this upload")]
    public async Task Upload_WhenErrorContainsNotAllowed_Returns415(string errorMessage)
    {
        _mediator.Setup(m => m.Send(It.IsAny<UploadDocumentCommand>(), It.IsAny<CancellationToken>()))
                 .ReturnsAsync(Result<DocumentDto>.Failure(errorMessage));

        var file = BuildFileMock(length: 1024);

        var result = await _sut.Upload(
            file.Object, Guid.NewGuid(), DocumentOwnerType.Borrower,
            DocumentType.Aadhaar, CancellationToken.None);

        var statusResult = result.Should().BeOfType<ObjectResult>().Subject;
        statusResult.StatusCode.Should().Be(StatusCodes.Status415UnsupportedMediaType);
        var body = statusResult.Value.Should().BeOfType<ApiResponse<object>>().Subject;
        body.Message.Should().Be(errorMessage);
    }

    [Fact]
    public async Task Upload_WhenGenericFailure_Returns400()
    {
        const string errorMsg = "Storage service unavailable";
        _mediator.Setup(m => m.Send(It.IsAny<UploadDocumentCommand>(), It.IsAny<CancellationToken>()))
                 .ReturnsAsync(Result<DocumentDto>.Failure(errorMsg));

        var file = BuildFileMock(length: 1024);

        var result = await _sut.Upload(
            file.Object, Guid.NewGuid(), DocumentOwnerType.Borrower,
            DocumentType.Aadhaar, CancellationToken.None);

        var bad = result.Should().BeOfType<BadRequestObjectResult>().Subject;
        bad.StatusCode.Should().Be(400);
        var body = bad.Value.Should().BeOfType<ApiResponse<object>>().Subject;
        body.Message.Should().Be(errorMsg);
    }

    // ── Upload: command construction ──────────────────────────────────────────

    [Fact]
    public async Task Upload_PassesCorrectOwnerIdAndTypeToCommand()
    {
        var ownerId = Guid.NewGuid();
        const DocumentOwnerType ownerType = DocumentOwnerType.LoanApplication;
        const DocumentType docType = DocumentType.PanCard;

        UploadDocumentCommand? captured = null;
        _mediator.Setup(m => m.Send(It.IsAny<UploadDocumentCommand>(), It.IsAny<CancellationToken>()))
                 .Callback<IRequest<Result<DocumentDto>>, CancellationToken>((cmd, _) =>
                     captured = (UploadDocumentCommand)cmd)
                 .ReturnsAsync(Result<DocumentDto>.Success(new DocumentDto { Id = Guid.NewGuid() }));

        var file = BuildFileMock(length: 512, fileName: "pan.jpg", contentType: "image/jpeg");

        await _sut.Upload(file.Object, ownerId, ownerType, docType, CancellationToken.None);

        captured.Should().NotBeNull();
        captured!.OwnerId.Should().Be(ownerId);
        captured.OwnerType.Should().Be(ownerType);
        captured.DocumentType.Should().Be(docType);
        captured.FileName.Should().Be("pan.jpg");
        captured.ContentType.Should().Be("image/jpeg");
    }

    // ── Helpers ───────────────────────────────────────────────────────────────

    private static Mock<IFormFile> BuildFileMock(
        long length = 1024,
        string fileName = "test.pdf",
        string contentType = "application/pdf")
    {
        var mock = new Mock<IFormFile>();
        mock.Setup(f => f.Length).Returns(length);
        mock.Setup(f => f.FileName).Returns(fileName);
        mock.Setup(f => f.ContentType).Returns(contentType);
        mock.Setup(f => f.OpenReadStream()).Returns(new MemoryStream(new byte[Math.Max(0, (int)length)]));
        return mock;
    }
}
