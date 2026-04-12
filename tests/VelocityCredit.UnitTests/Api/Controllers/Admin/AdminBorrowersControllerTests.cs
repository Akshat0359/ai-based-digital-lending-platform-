using FluentAssertions;
using MediatR;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Logging;
using Moq;
using VelocityCredit.AdminApi.Controllers;
using Xunit;
using VelocityCredit.Application.Common;
using VelocityCredit.Application.Lending.Commands.Borrower;
using VelocityCredit.Contracts.Common;
using VelocityCredit.Contracts.Lending;

namespace VelocityCredit.UnitTests.Api.Controllers.Admin;

/// <summary>
/// Unit tests for <see cref="AdminBorrowersController"/>.
/// Covers VerifyKyc and RejectKyc — both route "not found" errors to 404, others to 400.
/// </summary>
public sealed class AdminBorrowersControllerTests
{
    private readonly Mock<IMediator> _mediator = new();
    private readonly Mock<ILogger<AdminBorrowersController>> _logger = new();
    private readonly AdminBorrowersController _sut;

    public AdminBorrowersControllerTests()
    {
        _sut = new AdminBorrowersController(_mediator.Object, _logger.Object);
    }

    // ── VerifyKyc ─────────────────────────────────────────────────────────────

    [Fact]
    public async Task VerifyKyc_WhenSucceeds_Returns200WithProfile()
    {
        var profile = new BorrowerProfileDto { Id = Guid.NewGuid() };
        _mediator.Setup(m => m.Send(It.IsAny<VerifyKycCommand>(), It.IsAny<CancellationToken>()))
                 .ReturnsAsync(Result<BorrowerProfileDto>.Success(profile));

        var result = await _sut.VerifyKyc(Guid.NewGuid(), CancellationToken.None);

        var ok = result.Should().BeOfType<OkObjectResult>().Subject;
        ok.StatusCode.Should().Be(200);
        var body = ok.Value.Should().BeOfType<ApiResponse<BorrowerProfileDto>>().Subject;
        body.Data.Should().Be(profile);
        body.Success.Should().BeTrue();
    }

    [Fact]
    public async Task VerifyKyc_WhenBorrowerNotFound_Returns404()
    {
        _mediator.Setup(m => m.Send(It.IsAny<VerifyKycCommand>(), It.IsAny<CancellationToken>()))
                 .ReturnsAsync(Result<BorrowerProfileDto>.Failure("Borrower not found"));

        var result = await _sut.VerifyKyc(Guid.NewGuid(), CancellationToken.None);

        result.Should().BeOfType<NotFoundObjectResult>().Which.StatusCode.Should().Be(404);
    }

    [Fact]
    public async Task VerifyKyc_WhenKycNotInSubmittedStatus_Returns400()
    {
        _mediator.Setup(m => m.Send(It.IsAny<VerifyKycCommand>(), It.IsAny<CancellationToken>()))
                 .ReturnsAsync(Result<BorrowerProfileDto>.Failure("KYC is not in Submitted status"));

        var result = await _sut.VerifyKyc(Guid.NewGuid(), CancellationToken.None);

        result.Should().BeOfType<BadRequestObjectResult>().Which.StatusCode.Should().Be(400);
    }

    [Theory]
    [InlineData("borrower not found")]           // lowercase
    [InlineData("Borrower Not Found")]           // title case
    [InlineData("Record not found in database")] // partial match
    public async Task VerifyKyc_WhenErrorContainsNotFound_Returns404(string errorMessage)
    {
        _mediator.Setup(m => m.Send(It.IsAny<VerifyKycCommand>(), It.IsAny<CancellationToken>()))
                 .ReturnsAsync(Result<BorrowerProfileDto>.Failure(errorMessage));

        var result = await _sut.VerifyKyc(Guid.NewGuid(), CancellationToken.None);

        result.Should().BeOfType<NotFoundObjectResult>().Which.StatusCode.Should().Be(404);
    }

    // ── RejectKyc ─────────────────────────────────────────────────────────────

    [Fact]
    public async Task RejectKyc_WhenSucceeds_Returns200WithProfile()
    {
        var profile = new BorrowerProfileDto { Id = Guid.NewGuid() };
        _mediator.Setup(m => m.Send(It.IsAny<RejectKycCommand>(), It.IsAny<CancellationToken>()))
                 .ReturnsAsync(Result<BorrowerProfileDto>.Success(profile));

        var request = new RejectKycRequest { RejectionReason = "Documents unclear" };
        var result = await _sut.RejectKyc(Guid.NewGuid(), request, CancellationToken.None);

        var ok = result.Should().BeOfType<OkObjectResult>().Subject;
        ok.StatusCode.Should().Be(200);
        var body = ok.Value.Should().BeOfType<ApiResponse<BorrowerProfileDto>>().Subject;
        body.Data.Should().Be(profile);
    }

    [Fact]
    public async Task RejectKyc_WhenBorrowerNotFound_Returns404()
    {
        _mediator.Setup(m => m.Send(It.IsAny<RejectKycCommand>(), It.IsAny<CancellationToken>()))
                 .ReturnsAsync(Result<BorrowerProfileDto>.Failure("Borrower not found"));

        var request = new RejectKycRequest { RejectionReason = "Test" };
        var result = await _sut.RejectKyc(Guid.NewGuid(), request, CancellationToken.None);

        result.Should().BeOfType<NotFoundObjectResult>().Which.StatusCode.Should().Be(404);
    }

    [Fact]
    public async Task RejectKyc_WhenKycNotInSubmittedStatus_Returns400()
    {
        _mediator.Setup(m => m.Send(It.IsAny<RejectKycCommand>(), It.IsAny<CancellationToken>()))
                 .ReturnsAsync(Result<BorrowerProfileDto>.Failure("KYC must be in Submitted status to reject"));

        var request = new RejectKycRequest { RejectionReason = "Reason" };
        var result = await _sut.RejectKyc(Guid.NewGuid(), request, CancellationToken.None);

        result.Should().BeOfType<BadRequestObjectResult>().Which.StatusCode.Should().Be(400);
    }

    [Fact]
    public async Task RejectKyc_PassesBorrowerIdAndReasonToCommand()
    {
        var borrowerId = Guid.NewGuid();
        const string reason = "Aadhaar photo is blurry";

        RejectKycCommand? captured = null;
        _mediator.Setup(m => m.Send(It.IsAny<RejectKycCommand>(), It.IsAny<CancellationToken>()))
                 .Callback<IRequest<Result<BorrowerProfileDto>>, CancellationToken>((cmd, _) =>
                     captured = (RejectKycCommand)cmd)
                 .ReturnsAsync(Result<BorrowerProfileDto>.Success(new BorrowerProfileDto()));

        var request = new RejectKycRequest { RejectionReason = reason };
        await _sut.RejectKyc(borrowerId, request, CancellationToken.None);

        captured.Should().NotBeNull();
        captured!.BorrowerId.Should().Be(borrowerId);
        captured.RejectionReason.Should().Be(reason);
    }
}
