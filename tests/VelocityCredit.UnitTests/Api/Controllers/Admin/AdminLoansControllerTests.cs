using FluentAssertions;
using MediatR;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Logging;
using Moq;
using VelocityCredit.AdminApi.Controllers;
using Xunit;
using VelocityCredit.Application.Common;
using VelocityCredit.Application.Lending.Commands.Document;
using VelocityCredit.Application.Lending.Commands.Loan;
using VelocityCredit.Contracts.Common;
using VelocityCredit.Contracts.Lending;

namespace VelocityCredit.UnitTests.Api.Controllers.Admin;

/// <summary>
/// Unit tests for <see cref="AdminLoansController"/>.
/// Covers Disburse, VerifyDocument, and RejectDocument.
/// All three endpoints: success → 200, "not found" error → 404, other error → 400.
/// </summary>
public sealed class AdminLoansControllerTests
{
    private readonly Mock<IMediator> _mediator = new();
    private readonly Mock<ILogger<AdminLoansController>> _logger = new();
    private readonly AdminLoansController _sut;

    public AdminLoansControllerTests()
    {
        _sut = new AdminLoansController(_mediator.Object, _logger.Object);
    }

    // ── Disburse ──────────────────────────────────────────────────────────────

    [Fact]
    public async Task Disburse_WhenSucceeds_Returns200WithLoanDetail()
    {
        var loanDetail = new LoanDetailDto { Id = Guid.NewGuid() };
        _mediator.Setup(m => m.Send(It.IsAny<MarkLoanDisbursedCommand>(), It.IsAny<CancellationToken>()))
                 .ReturnsAsync(Result<LoanDetailDto>.Success(loanDetail));

        var request = new MarkLoanDisbursedRequest { DisbursementTransactionId = "TXN-001" };
        var result = await _sut.Disburse(loanDetail.Id, request, CancellationToken.None);

        var ok = result.Should().BeOfType<OkObjectResult>().Subject;
        ok.StatusCode.Should().Be(200);
        var body = ok.Value.Should().BeOfType<ApiResponse<LoanDetailDto>>().Subject;
        body.Data.Should().Be(loanDetail);
        body.Success.Should().BeTrue();
    }

    [Fact]
    public async Task Disburse_WhenLoanNotFound_Returns404()
    {
        _mediator.Setup(m => m.Send(It.IsAny<MarkLoanDisbursedCommand>(), It.IsAny<CancellationToken>()))
                 .ReturnsAsync(Result<LoanDetailDto>.Failure("Loan not found"));

        var request = new MarkLoanDisbursedRequest();
        var result = await _sut.Disburse(Guid.NewGuid(), request, CancellationToken.None);

        result.Should().BeOfType<NotFoundObjectResult>().Which.StatusCode.Should().Be(404);
    }

    [Fact]
    public async Task Disburse_WhenLoanNotInSanctionedStatus_Returns400()
    {
        _mediator.Setup(m => m.Send(It.IsAny<MarkLoanDisbursedCommand>(), It.IsAny<CancellationToken>()))
                 .ReturnsAsync(Result<LoanDetailDto>.Failure("Loan is not in Sanctioned status"));

        var request = new MarkLoanDisbursedRequest();
        var result = await _sut.Disburse(Guid.NewGuid(), request, CancellationToken.None);

        result.Should().BeOfType<BadRequestObjectResult>().Which.StatusCode.Should().Be(400);
    }

    [Theory]
    [InlineData("loan not found")]
    [InlineData("Loan Not Found")]
    [InlineData("Entity not found in database")]
    public async Task Disburse_WhenErrorContainsNotFound_Returns404(string errorMessage)
    {
        _mediator.Setup(m => m.Send(It.IsAny<MarkLoanDisbursedCommand>(), It.IsAny<CancellationToken>()))
                 .ReturnsAsync(Result<LoanDetailDto>.Failure(errorMessage));

        var result = await _sut.Disburse(Guid.NewGuid(), new MarkLoanDisbursedRequest(), CancellationToken.None);

        result.Should().BeOfType<NotFoundObjectResult>().Which.StatusCode.Should().Be(404);
    }

    [Fact]
    public async Task Disburse_UsesUtcNowWhenDisbursedAtIsNull()
    {
        MarkLoanDisbursedCommand? captured = null;
        _mediator.Setup(m => m.Send(It.IsAny<MarkLoanDisbursedCommand>(), It.IsAny<CancellationToken>()))
                 .Callback<IRequest<Result<LoanDetailDto>>, CancellationToken>((cmd, _) =>
                     captured = (MarkLoanDisbursedCommand)cmd)
                 .ReturnsAsync(Result<LoanDetailDto>.Success(new LoanDetailDto()));

        var before = DateTime.UtcNow;
        await _sut.Disburse(Guid.NewGuid(), new MarkLoanDisbursedRequest { DisbursedAt = null }, CancellationToken.None);
        var after = DateTime.UtcNow;

        captured.Should().NotBeNull();
        captured!.DisbursedAt.Should().BeOnOrAfter(before).And.BeOnOrBefore(after);
    }

    // ── VerifyDocument ────────────────────────────────────────────────────────

    [Fact]
    public async Task VerifyDocument_WhenSucceeds_Returns200WithDocumentDto()
    {
        var doc = new DocumentDto { Id = Guid.NewGuid() };
        _mediator.Setup(m => m.Send(It.IsAny<VerifyDocumentCommand>(), It.IsAny<CancellationToken>()))
                 .ReturnsAsync(Result<DocumentDto>.Success(doc));

        var result = await _sut.VerifyDocument(Guid.NewGuid(), doc.Id, CancellationToken.None);

        var ok = result.Should().BeOfType<OkObjectResult>().Subject;
        ok.StatusCode.Should().Be(200);
        var body = ok.Value.Should().BeOfType<ApiResponse<DocumentDto>>().Subject;
        body.Data.Should().Be(doc);
    }

    [Fact]
    public async Task VerifyDocument_WhenDocumentNotFound_Returns404()
    {
        _mediator.Setup(m => m.Send(It.IsAny<VerifyDocumentCommand>(), It.IsAny<CancellationToken>()))
                 .ReturnsAsync(Result<DocumentDto>.Failure("Document not found"));

        var result = await _sut.VerifyDocument(Guid.NewGuid(), Guid.NewGuid(), CancellationToken.None);

        result.Should().BeOfType<NotFoundObjectResult>().Which.StatusCode.Should().Be(404);
    }

    [Fact]
    public async Task VerifyDocument_WhenDocumentNotInPendingStatus_Returns400()
    {
        _mediator.Setup(m => m.Send(It.IsAny<VerifyDocumentCommand>(), It.IsAny<CancellationToken>()))
                 .ReturnsAsync(Result<DocumentDto>.Failure("Document is already verified"));

        var result = await _sut.VerifyDocument(Guid.NewGuid(), Guid.NewGuid(), CancellationToken.None);

        result.Should().BeOfType<BadRequestObjectResult>().Which.StatusCode.Should().Be(400);
    }

    // ── RejectDocument ────────────────────────────────────────────────────────

    [Fact]
    public async Task RejectDocument_WhenSucceeds_Returns200WithDocumentDto()
    {
        var doc = new DocumentDto { Id = Guid.NewGuid() };
        _mediator.Setup(m => m.Send(It.IsAny<RejectDocumentCommand>(), It.IsAny<CancellationToken>()))
                 .ReturnsAsync(Result<DocumentDto>.Success(doc));

        var request = new RejectDocumentRequest { RejectionReason = "Photo is blurry" };
        var result = await _sut.RejectDocument(Guid.NewGuid(), doc.Id, request, CancellationToken.None);

        var ok = result.Should().BeOfType<OkObjectResult>().Subject;
        ok.StatusCode.Should().Be(200);
        var body = ok.Value.Should().BeOfType<ApiResponse<DocumentDto>>().Subject;
        body.Data.Should().Be(doc);
    }

    [Fact]
    public async Task RejectDocument_WhenDocumentNotFound_Returns404()
    {
        _mediator.Setup(m => m.Send(It.IsAny<RejectDocumentCommand>(), It.IsAny<CancellationToken>()))
                 .ReturnsAsync(Result<DocumentDto>.Failure("Document not found"));

        var request = new RejectDocumentRequest { RejectionReason = "Reason" };
        var result = await _sut.RejectDocument(Guid.NewGuid(), Guid.NewGuid(), request, CancellationToken.None);

        result.Should().BeOfType<NotFoundObjectResult>().Which.StatusCode.Should().Be(404);
    }

    [Fact]
    public async Task RejectDocument_WhenDocumentNotInPendingStatus_Returns400()
    {
        _mediator.Setup(m => m.Send(It.IsAny<RejectDocumentCommand>(), It.IsAny<CancellationToken>()))
                 .ReturnsAsync(Result<DocumentDto>.Failure("Document is not in Pending status"));

        var request = new RejectDocumentRequest { RejectionReason = "Reason" };
        var result = await _sut.RejectDocument(Guid.NewGuid(), Guid.NewGuid(), request, CancellationToken.None);

        result.Should().BeOfType<BadRequestObjectResult>().Which.StatusCode.Should().Be(400);
    }

    [Fact]
    public async Task RejectDocument_PassesDocumentIdAndReasonToCommand()
    {
        var documentId = Guid.NewGuid();
        const string reason = "Signature mismatch";

        RejectDocumentCommand? captured = null;
        _mediator.Setup(m => m.Send(It.IsAny<RejectDocumentCommand>(), It.IsAny<CancellationToken>()))
                 .Callback<IRequest<Result<DocumentDto>>, CancellationToken>((cmd, _) =>
                     captured = (RejectDocumentCommand)cmd)
                 .ReturnsAsync(Result<DocumentDto>.Success(new DocumentDto()));

        var request = new RejectDocumentRequest { RejectionReason = reason };
        await _sut.RejectDocument(Guid.NewGuid(), documentId, request, CancellationToken.None);

        captured.Should().NotBeNull();
        captured!.DocumentId.Should().Be(documentId);
        captured.RejectionReason.Should().Be(reason);
    }
}
