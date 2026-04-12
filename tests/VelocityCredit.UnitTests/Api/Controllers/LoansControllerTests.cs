using FluentAssertions;
using MediatR;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Logging;
using Moq;
using VelocityCredit.Api.Controllers;
using Xunit;
using VelocityCredit.Application.Lending.Queries.Loan;
using VelocityCredit.Contracts.Common;
using VelocityCredit.Contracts.Lending;
using VelocityCredit.Domain.Enums;

namespace VelocityCredit.UnitTests.Api.Controllers;

/// <summary>
/// Unit tests for <see cref="LoansController"/>.
/// Covers GetMyLoans, GetLoan, GetRepaymentSchedule, GetDashboard.
/// </summary>
public sealed class LoansControllerTests
{
    private readonly Mock<IMediator> _mediator = new();
    private readonly Mock<ILogger<LoansController>> _logger = new();
    private readonly LoansController _sut;

    public LoansControllerTests()
    {
        _sut = new LoansController(_mediator.Object, _logger.Object);
    }

    // ── GetMyLoans ────────────────────────────────────────────────────────────

    [Fact]
    public async Task GetMyLoans_Returns200WithPagedList()
    {
        var paged = PagedResult<LoanSummaryDto>.Create(
            [new LoanSummaryDto { Id = Guid.NewGuid() }], 1, 20, 1);

        _mediator.Setup(m => m.Send(It.IsAny<GetMyLoansQuery>(), It.IsAny<CancellationToken>()))
                 .ReturnsAsync(paged);

        var result = await _sut.GetMyLoans(null, 1, 20, CancellationToken.None);

        var ok = result.Should().BeOfType<OkObjectResult>().Subject;
        ok.StatusCode.Should().Be(200);
        var body = ok.Value.Should().BeOfType<ApiResponse<PagedResult<LoanSummaryDto>>>().Subject;
        body.Success.Should().BeTrue();
        body.Data.Should().Be(paged);
    }

    [Theory]
    [InlineData(0, 1)]
    [InlineData(-1, 1)]
    public async Task GetMyLoans_ClampsPageNumberBelow1(int rawPage, int expectedPage)
    {
        GetMyLoansQuery? captured = null;
        _mediator.Setup(m => m.Send(It.IsAny<GetMyLoansQuery>(), It.IsAny<CancellationToken>()))
                 .Callback<IRequest<PagedResult<LoanSummaryDto>>, CancellationToken>((q, _) =>
                     captured = (GetMyLoansQuery)q)
                 .ReturnsAsync(PagedResult<LoanSummaryDto>.Create([], 1, 20, 0));

        await _sut.GetMyLoans(null, rawPage, 20, CancellationToken.None);

        captured!.PageNumber.Should().Be(expectedPage);
    }

    [Theory]
    [InlineData(0, 1)]
    [InlineData(500, 100)]
    public async Task GetMyLoans_ClampsPageSize(int rawSize, int expectedSize)
    {
        GetMyLoansQuery? captured = null;
        _mediator.Setup(m => m.Send(It.IsAny<GetMyLoansQuery>(), It.IsAny<CancellationToken>()))
                 .Callback<IRequest<PagedResult<LoanSummaryDto>>, CancellationToken>((q, _) =>
                     captured = (GetMyLoansQuery)q)
                 .ReturnsAsync(PagedResult<LoanSummaryDto>.Create([], 1, expectedSize, 0));

        await _sut.GetMyLoans(null, 1, rawSize, CancellationToken.None);

        captured!.PageSize.Should().Be(expectedSize);
    }

    // ── GetLoan ───────────────────────────────────────────────────────────────

    [Fact]
    public async Task GetLoan_WhenFound_Returns200WithLoanDetail()
    {
        var loanId = Guid.NewGuid();
        var detail = new LoanDetailDto { Id = loanId };
        _mediator.Setup(m => m.Send(It.IsAny<GetLoanByIdQuery>(), It.IsAny<CancellationToken>()))
                 .ReturnsAsync(detail);

        var result = await _sut.GetLoan(loanId, CancellationToken.None);

        var ok = result.Should().BeOfType<OkObjectResult>().Subject;
        ok.StatusCode.Should().Be(200);
        var body = ok.Value.Should().BeOfType<ApiResponse<LoanDetailDto>>().Subject;
        body.Data.Should().Be(detail);
    }

    [Fact]
    public async Task GetLoan_WhenNotFound_Returns404()
    {
        _mediator.Setup(m => m.Send(It.IsAny<GetLoanByIdQuery>(), It.IsAny<CancellationToken>()))
                 .ReturnsAsync((LoanDetailDto?)null);

        var result = await _sut.GetLoan(Guid.NewGuid(), CancellationToken.None);

        result.Should().BeOfType<NotFoundObjectResult>().Which.StatusCode.Should().Be(404);
    }

    // ── GetRepaymentSchedule ──────────────────────────────────────────────────

    [Fact]
    public async Task GetRepaymentSchedule_WhenFound_Returns200WithSchedule()
    {
        var schedule = new List<EmiDto> { new() { InstallmentNumber = 1 } };
        _mediator.Setup(m => m.Send(It.IsAny<GetRepaymentScheduleQuery>(), It.IsAny<CancellationToken>()))
                 .ReturnsAsync(schedule);

        var result = await _sut.GetRepaymentSchedule(Guid.NewGuid(), CancellationToken.None);

        var ok = result.Should().BeOfType<OkObjectResult>().Subject;
        ok.StatusCode.Should().Be(200);
        var body = ok.Value.Should().BeOfType<ApiResponse<List<EmiDto>>>().Subject;
        body.Data.Should().BeEquivalentTo(schedule);
    }

    [Fact]
    public async Task GetRepaymentSchedule_WhenNotFound_Returns404()
    {
        _mediator.Setup(m => m.Send(It.IsAny<GetRepaymentScheduleQuery>(), It.IsAny<CancellationToken>()))
                 .ReturnsAsync((List<EmiDto>?)null);

        var result = await _sut.GetRepaymentSchedule(Guid.NewGuid(), CancellationToken.None);

        result.Should().BeOfType<NotFoundObjectResult>().Which.StatusCode.Should().Be(404);
    }

    // ── GetDashboard ──────────────────────────────────────────────────────────

    [Fact]
    public async Task GetDashboard_Returns200WithSummary()
    {
        var summary = new DashboardSummaryDto { ActiveLoans = new ActiveLoansSummary { Count = 2 } };
        _mediator.Setup(m => m.Send(It.IsAny<GetDashboardSummaryQuery>(), It.IsAny<CancellationToken>()))
                 .ReturnsAsync(summary);

        var result = await _sut.GetDashboard(CancellationToken.None);

        var ok = result.Should().BeOfType<OkObjectResult>().Subject;
        ok.StatusCode.Should().Be(200);
        var body = ok.Value.Should().BeOfType<ApiResponse<DashboardSummaryDto>>().Subject;
        body.Data.Should().Be(summary);
    }
}
