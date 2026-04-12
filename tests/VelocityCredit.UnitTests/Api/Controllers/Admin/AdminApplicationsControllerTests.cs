using FluentAssertions;
using MediatR;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Logging;
using Moq;
using VelocityCredit.AdminApi.Controllers;
using Xunit;
using VelocityCredit.Application.Common;
using VelocityCredit.Application.Lending.Commands.LoanApplication;
using VelocityCredit.Application.Lending.Queries.LoanApplication;
using VelocityCredit.Contracts.Common;
using VelocityCredit.Contracts.Lending;

namespace VelocityCredit.UnitTests.Api.Controllers.Admin;

/// <summary>
/// Unit tests for <see cref="AdminApplicationsController"/>.
/// Covers GetQueue (with paging clamps), GetDetail, PickUp, and Review (approve/reject message).
/// </summary>
public sealed class AdminApplicationsControllerTests
{
    private readonly Mock<IMediator> _mediator = new();
    private readonly Mock<ILogger<AdminApplicationsController>> _logger = new();
    private readonly AdminApplicationsController _sut;

    public AdminApplicationsControllerTests()
    {
        _sut = new AdminApplicationsController(_mediator.Object, _logger.Object);
    }

    // ── GetQueue ──────────────────────────────────────────────────────────────

    [Fact]
    public async Task GetQueue_Returns200WithPagedList()
    {
        var paged = PagedResult<LoanApplicationSummaryDto>.Create(
            [new LoanApplicationSummaryDto { Id = Guid.NewGuid() }], 1, 20, 1);

        _mediator.Setup(m => m.Send(It.IsAny<GetAdminApplicationQueueQuery>(), It.IsAny<CancellationToken>()))
                 .ReturnsAsync(paged);

        var result = await _sut.GetQueue(
            null, null, null, null, null, "CreatedAt", false, 1, 20, CancellationToken.None);

        var ok = result.Should().BeOfType<OkObjectResult>().Subject;
        ok.StatusCode.Should().Be(200);
        var body = ok.Value.Should().BeOfType<ApiResponse<PagedResult<LoanApplicationSummaryDto>>>().Subject;
        body.Success.Should().BeTrue();
        body.Data.Should().Be(paged);
    }

    [Theory]
    [InlineData(0, 1)]
    [InlineData(-2, 1)]
    public async Task GetQueue_ClampsPageNumber(int rawPage, int expectedPage)
    {
        GetAdminApplicationQueueQuery? captured = null;
        _mediator.Setup(m => m.Send(It.IsAny<GetAdminApplicationQueueQuery>(), It.IsAny<CancellationToken>()))
                 .Callback<IRequest<PagedResult<LoanApplicationSummaryDto>>, CancellationToken>((q, _) =>
                     captured = (GetAdminApplicationQueueQuery)q)
                 .ReturnsAsync(PagedResult<LoanApplicationSummaryDto>.Create([], 1, 20, 0));

        await _sut.GetQueue(
            null, null, null, null, null, "CreatedAt", false, rawPage, 20, CancellationToken.None);

        captured!.PageNumber.Should().Be(expectedPage);
    }

    [Theory]
    [InlineData(0, 1)]
    [InlineData(999, 100)]
    public async Task GetQueue_ClampsPageSize(int rawSize, int expectedSize)
    {
        GetAdminApplicationQueueQuery? captured = null;
        _mediator.Setup(m => m.Send(It.IsAny<GetAdminApplicationQueueQuery>(), It.IsAny<CancellationToken>()))
                 .Callback<IRequest<PagedResult<LoanApplicationSummaryDto>>, CancellationToken>((q, _) =>
                     captured = (GetAdminApplicationQueueQuery)q)
                 .ReturnsAsync(PagedResult<LoanApplicationSummaryDto>.Create([], 1, expectedSize, 0));

        await _sut.GetQueue(
            null, null, null, null, null, "CreatedAt", false, 1, rawSize, CancellationToken.None);

        captured!.PageSize.Should().Be(expectedSize);
    }

    // ── GetDetail ─────────────────────────────────────────────────────────────

    [Fact]
    public async Task GetDetail_WhenFound_Returns200WithDetail()
    {
        var appId = Guid.NewGuid();
        var detail = new AdminApplicationDetailDto { Id = appId };
        _mediator.Setup(m => m.Send(It.IsAny<GetAdminApplicationDetailQuery>(), It.IsAny<CancellationToken>()))
                 .ReturnsAsync(detail);

        var result = await _sut.GetDetail(appId, CancellationToken.None);

        var ok = result.Should().BeOfType<OkObjectResult>().Subject;
        ok.StatusCode.Should().Be(200);
        var body = ok.Value.Should().BeOfType<ApiResponse<AdminApplicationDetailDto>>().Subject;
        body.Data.Should().Be(detail);
    }

    [Fact]
    public async Task GetDetail_WhenNotFound_Returns404()
    {
        _mediator.Setup(m => m.Send(It.IsAny<GetAdminApplicationDetailQuery>(), It.IsAny<CancellationToken>()))
                 .ReturnsAsync((AdminApplicationDetailDto?)null);

        var result = await _sut.GetDetail(Guid.NewGuid(), CancellationToken.None);

        result.Should().BeOfType<NotFoundObjectResult>().Which.StatusCode.Should().Be(404);
    }

    // ── PickUp ────────────────────────────────────────────────────────────────

    [Fact]
    public async Task PickUp_WhenSucceeds_Returns200()
    {
        var detail = new LoanApplicationDetailDto { Id = Guid.NewGuid() };
        _mediator.Setup(m => m.Send(It.IsAny<PickUpApplicationCommand>(), It.IsAny<CancellationToken>()))
                 .ReturnsAsync(Result<LoanApplicationDetailDto>.Success(detail));

        var result = await _sut.PickUp(detail.Id, CancellationToken.None);

        var ok = result.Should().BeOfType<OkObjectResult>().Subject;
        ok.StatusCode.Should().Be(200);
    }

    [Fact]
    public async Task PickUp_WhenApplicationNotInSubmittedStatus_Returns400()
    {
        _mediator.Setup(m => m.Send(It.IsAny<PickUpApplicationCommand>(), It.IsAny<CancellationToken>()))
                 .ReturnsAsync(Result<LoanApplicationDetailDto>.Failure("Application is not in Submitted status"));

        var result = await _sut.PickUp(Guid.NewGuid(), CancellationToken.None);

        result.Should().BeOfType<BadRequestObjectResult>().Which.StatusCode.Should().Be(400);
    }

    // ── Review ────────────────────────────────────────────────────────────────

    [Fact]
    public async Task Review_WhenApproved_Returns200WithApprovalMessage()
    {
        var detail = new LoanApplicationDetailDto { Id = Guid.NewGuid() };
        _mediator.Setup(m => m.Send(It.IsAny<ReviewApplicationCommand>(), It.IsAny<CancellationToken>()))
                 .ReturnsAsync(Result<LoanApplicationDetailDto>.Success(detail));

        var request = new ReviewApplicationRequest
        {
            Approve = true,
            ApprovedAmount = 100000m,
            ApprovedTenureMonths = 12
        };

        var result = await _sut.Review(detail.Id, request, CancellationToken.None);

        var ok = result.Should().BeOfType<OkObjectResult>().Subject;
        ok.StatusCode.Should().Be(200);
        var body = ok.Value.Should().BeOfType<ApiResponse<LoanApplicationDetailDto>>().Subject;
        body.Message.Should().Be("Application approved");
    }

    [Fact]
    public async Task Review_WhenRejected_Returns200WithRejectionMessage()
    {
        var detail = new LoanApplicationDetailDto { Id = Guid.NewGuid() };
        _mediator.Setup(m => m.Send(It.IsAny<ReviewApplicationCommand>(), It.IsAny<CancellationToken>()))
                 .ReturnsAsync(Result<LoanApplicationDetailDto>.Success(detail));

        var request = new ReviewApplicationRequest
        {
            Approve = false,
            RejectionReason = "Insufficient income"
        };

        var result = await _sut.Review(detail.Id, request, CancellationToken.None);

        var ok = result.Should().BeOfType<OkObjectResult>().Subject;
        ok.StatusCode.Should().Be(200);
        var body = ok.Value.Should().BeOfType<ApiResponse<LoanApplicationDetailDto>>().Subject;
        body.Message.Should().Be("Application rejected");
    }

    [Fact]
    public async Task Review_WhenFails_Returns400()
    {
        _mediator.Setup(m => m.Send(It.IsAny<ReviewApplicationCommand>(), It.IsAny<CancellationToken>()))
                 .ReturnsAsync(Result<LoanApplicationDetailDto>.Failure("Application not in UnderReview status"));

        var request = new ReviewApplicationRequest { Approve = true };
        var result = await _sut.Review(Guid.NewGuid(), request, CancellationToken.None);

        result.Should().BeOfType<BadRequestObjectResult>().Which.StatusCode.Should().Be(400);
    }
}
