using FluentAssertions;
using MediatR;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Logging;
using Moq;
using VelocityCredit.Api.Controllers;
using VelocityCredit.Application.Analytics.Commands;
using VelocityCredit.Application.Analytics.Queries;
using VelocityCredit.Application.Common;
using VelocityCredit.Contracts.Analytics;
using VelocityCredit.Contracts.Common;
using Xunit;

namespace VelocityCredit.UnitTests.Api.Controllers;

/// <summary>
/// Unit tests for <see cref="AnalyticsController"/>.
/// Covers GetLogs, GetTransactions, GetStatement, analysis endpoints, and OverrideCategory.
/// Upload is excluded (IFormFile mock complexity).
/// </summary>
public sealed class AnalyticsControllerTests
{
    private readonly Mock<IMediator> _mediator = new();
    private readonly Mock<ILogger<AnalyticsController>> _logger = new();
    private readonly AnalyticsController _sut;

    public AnalyticsControllerTests()
    {
        _sut = new AnalyticsController(_mediator.Object, _logger.Object);
    }

    // ── GetLogs ───────────────────────────────────────────────────────────────

    [Fact]
    public async Task GetLogs_Returns200WithPagedResult()
    {
        var paged = new PagedTransactionLogResult(
            [new TransactionLogSummaryDto { Id = Guid.NewGuid(), FileName = "stmt.pdf" }], 1, 1, 20);

        _mediator.Setup(m => m.Send(It.IsAny<GetTransactionLogsQuery>(), It.IsAny<CancellationToken>()))
                 .ReturnsAsync(Result<PagedTransactionLogResult>.Success(paged));

        var result = await _sut.GetLogs(1, 20, CancellationToken.None);

        var ok = result.Should().BeOfType<OkObjectResult>().Subject;
        ok.StatusCode.Should().Be(200);
        var body = ok.Value.Should().BeOfType<ApiResponse<PagedTransactionLogResult>>().Subject;
        body.Success.Should().BeTrue();
        body.Data.Should().Be(paged);
    }

    [Theory]
    [InlineData(0, 1)]
    [InlineData(-1, 1)]
    public async Task GetLogs_ClampsPageNumber(int rawPage, int expectedPage)
    {
        GetTransactionLogsQuery? captured = null;
        _mediator.Setup(m => m.Send(It.IsAny<GetTransactionLogsQuery>(), It.IsAny<CancellationToken>()))
                 .Callback<IRequest<Result<PagedTransactionLogResult>>, CancellationToken>((q, _) =>
                     captured = (GetTransactionLogsQuery)q)
                 .ReturnsAsync(Result<PagedTransactionLogResult>.Success(
                     new PagedTransactionLogResult([], 0, 1, 20)));

        await _sut.GetLogs(rawPage, 20, CancellationToken.None);

        captured!.PageNumber.Should().Be(expectedPage);
    }

    [Theory]
    [InlineData(0, 1)]
    [InlineData(500, 100)]
    public async Task GetLogs_ClampsPageSize(int rawSize, int expectedSize)
    {
        GetTransactionLogsQuery? captured = null;
        _mediator.Setup(m => m.Send(It.IsAny<GetTransactionLogsQuery>(), It.IsAny<CancellationToken>()))
                 .Callback<IRequest<Result<PagedTransactionLogResult>>, CancellationToken>((q, _) =>
                     captured = (GetTransactionLogsQuery)q)
                 .ReturnsAsync(Result<PagedTransactionLogResult>.Success(
                     new PagedTransactionLogResult([], 0, 1, expectedSize)));

        await _sut.GetLogs(1, rawSize, CancellationToken.None);

        captured!.PageSize.Should().Be(expectedSize);
    }

    // ── GetTransactions ───────────────────────────────────────────────────────

    [Fact]
    public async Task GetTransactions_WhenFound_Returns200()
    {
        var paged = new PagedTransactionRecordResult(
            [new TransactionRecordDto { Id = Guid.NewGuid(), Amount = 1500m }], 1, 1, 20);

        _mediator.Setup(m => m.Send(It.IsAny<GetTransactionRecordsQuery>(), It.IsAny<CancellationToken>()))
                 .ReturnsAsync(Result<PagedTransactionRecordResult>.Success(paged));

        var result = await _sut.GetTransactions(Guid.NewGuid(), null, null, null, null, 1, 20, CancellationToken.None);

        var ok = result.Should().BeOfType<OkObjectResult>().Subject;
        ok.StatusCode.Should().Be(200);
        var body = ok.Value.Should().BeOfType<ApiResponse<PagedTransactionRecordResult>>().Subject;
        body.Success.Should().BeTrue();
        body.Data.Should().Be(paged);
    }

    [Fact]
    public async Task GetTransactions_WhenNotFound_Returns404()
    {
        _mediator.Setup(m => m.Send(It.IsAny<GetTransactionRecordsQuery>(), It.IsAny<CancellationToken>()))
                 .ReturnsAsync(Result<PagedTransactionRecordResult>.Failure("Transaction log not found"));

        var result = await _sut.GetTransactions(Guid.NewGuid(), null, null, null, null, 1, 20, CancellationToken.None);

        result.Should().BeOfType<NotFoundObjectResult>().Which.StatusCode.Should().Be(404);
    }

    // ── GetStatement ──────────────────────────────────────────────────────────

    [Fact]
    public async Task GetStatement_WhenFound_Returns200()
    {
        var dto = new FinancialStatementDto { Id = Guid.NewGuid(), TotalIncome = 80000m };
        _mediator.Setup(m => m.Send(It.IsAny<GetFinancialStatementQuery>(), It.IsAny<CancellationToken>()))
                 .ReturnsAsync(Result<FinancialStatementDto>.Success(dto));

        var result = await _sut.GetStatement(Guid.NewGuid(), CancellationToken.None);

        var ok = result.Should().BeOfType<OkObjectResult>().Subject;
        ok.StatusCode.Should().Be(200);
        var body = ok.Value.Should().BeOfType<ApiResponse<FinancialStatementDto>>().Subject;
        body.Success.Should().BeTrue();
        body.Data.Should().Be(dto);
    }

    [Fact]
    public async Task GetStatement_WhenNotFound_Returns404()
    {
        _mediator.Setup(m => m.Send(It.IsAny<GetFinancialStatementQuery>(), It.IsAny<CancellationToken>()))
                 .ReturnsAsync(Result<FinancialStatementDto>.Failure("Statement not found"));

        var result = await _sut.GetStatement(Guid.NewGuid(), CancellationToken.None);

        result.Should().BeOfType<NotFoundObjectResult>().Which.StatusCode.Should().Be(404);
    }

    // ── GetIncomeAnalysis ─────────────────────────────────────────────────────

    [Fact]
    public async Task GetIncomeAnalysis_WhenFound_Returns200()
    {
        var dto = new IncomeAnalysisDto { TotalIncome = 80000m, AverageMonthlyIncome = 40000m };
        _mediator.Setup(m => m.Send(It.IsAny<GetIncomeAnalysisQuery>(), It.IsAny<CancellationToken>()))
                 .ReturnsAsync(Result<IncomeAnalysisDto>.Success(dto));

        var result = await _sut.GetIncomeAnalysis(Guid.NewGuid(), CancellationToken.None);

        var ok = result.Should().BeOfType<OkObjectResult>().Subject;
        ok.StatusCode.Should().Be(200);
        var body = ok.Value.Should().BeOfType<ApiResponse<IncomeAnalysisDto>>().Subject;
        body.Success.Should().BeTrue();
        body.Data.Should().Be(dto);
    }

    [Fact]
    public async Task GetIncomeAnalysis_WhenNotFound_Returns404()
    {
        _mediator.Setup(m => m.Send(It.IsAny<GetIncomeAnalysisQuery>(), It.IsAny<CancellationToken>()))
                 .ReturnsAsync(Result<IncomeAnalysisDto>.Failure("Statement not found"));

        var result = await _sut.GetIncomeAnalysis(Guid.NewGuid(), CancellationToken.None);

        result.Should().BeOfType<NotFoundObjectResult>().Which.StatusCode.Should().Be(404);
    }

    // ── GetExpenseAnalysis ────────────────────────────────────────────────────

    [Fact]
    public async Task GetExpenseAnalysis_WhenFound_Returns200()
    {
        var dto = new ExpenseAnalysisDto { TotalExpenses = 35000m, AverageMonthlyExpenses = 17500m };
        _mediator.Setup(m => m.Send(It.IsAny<GetExpenseAnalysisQuery>(), It.IsAny<CancellationToken>()))
                 .ReturnsAsync(Result<ExpenseAnalysisDto>.Success(dto));

        var result = await _sut.GetExpenseAnalysis(Guid.NewGuid(), CancellationToken.None);

        var ok = result.Should().BeOfType<OkObjectResult>().Subject;
        ok.StatusCode.Should().Be(200);
        var body = ok.Value.Should().BeOfType<ApiResponse<ExpenseAnalysisDto>>().Subject;
        body.Success.Should().BeTrue();
        body.Data.Should().Be(dto);
    }

    [Fact]
    public async Task GetExpenseAnalysis_WhenNotFound_Returns404()
    {
        _mediator.Setup(m => m.Send(It.IsAny<GetExpenseAnalysisQuery>(), It.IsAny<CancellationToken>()))
                 .ReturnsAsync(Result<ExpenseAnalysisDto>.Failure("Statement not found"));

        var result = await _sut.GetExpenseAnalysis(Guid.NewGuid(), CancellationToken.None);

        result.Should().BeOfType<NotFoundObjectResult>().Which.StatusCode.Should().Be(404);
    }

    // ── GetSavingsAnalysis ────────────────────────────────────────────────────

    [Fact]
    public async Task GetSavingsAnalysis_WhenFound_Returns200()
    {
        var dto = new SavingsAnalysisDto { NetSavings = 45000m, SavingsRate = 0.56m };
        _mediator.Setup(m => m.Send(It.IsAny<GetSavingsAnalysisQuery>(), It.IsAny<CancellationToken>()))
                 .ReturnsAsync(Result<SavingsAnalysisDto>.Success(dto));

        var result = await _sut.GetSavingsAnalysis(Guid.NewGuid(), CancellationToken.None);

        var ok = result.Should().BeOfType<OkObjectResult>().Subject;
        ok.StatusCode.Should().Be(200);
        var body = ok.Value.Should().BeOfType<ApiResponse<SavingsAnalysisDto>>().Subject;
        body.Success.Should().BeTrue();
        body.Data.Should().Be(dto);
    }

    [Fact]
    public async Task GetSavingsAnalysis_WhenNotFound_Returns404()
    {
        _mediator.Setup(m => m.Send(It.IsAny<GetSavingsAnalysisQuery>(), It.IsAny<CancellationToken>()))
                 .ReturnsAsync(Result<SavingsAnalysisDto>.Failure("Statement not found"));

        var result = await _sut.GetSavingsAnalysis(Guid.NewGuid(), CancellationToken.None);

        result.Should().BeOfType<NotFoundObjectResult>().Which.StatusCode.Should().Be(404);
    }

    // ── OverrideCategory ──────────────────────────────────────────────────────

    [Fact]
    public async Task OverrideCategory_WhenSuccess_Returns200()
    {
        var dto = new TransactionRecordDto { Id = Guid.NewGuid(), Category = "Food" };
        _mediator.Setup(m => m.Send(It.IsAny<OverrideCategoryCommand>(), It.IsAny<CancellationToken>()))
                 .ReturnsAsync(Result<TransactionRecordDto>.Success(dto));

        var request = new OverrideCategoryRequest { Category = "Food", SubCategory = "Groceries" };
        var result = await _sut.OverrideCategory(dto.Id, request, CancellationToken.None);

        var ok = result.Should().BeOfType<OkObjectResult>().Subject;
        ok.StatusCode.Should().Be(200);
        var body = ok.Value.Should().BeOfType<ApiResponse<TransactionRecordDto>>().Subject;
        body.Success.Should().BeTrue();
        body.Data.Should().Be(dto);
    }

    [Fact]
    public async Task OverrideCategory_WhenFailure_Returns400()
    {
        _mediator.Setup(m => m.Send(It.IsAny<OverrideCategoryCommand>(), It.IsAny<CancellationToken>()))
                 .ReturnsAsync(Result<TransactionRecordDto>.Failure("Invalid category"));

        var request = new OverrideCategoryRequest { Category = "" };
        var result = await _sut.OverrideCategory(Guid.NewGuid(), request, CancellationToken.None);

        result.Should().BeOfType<BadRequestObjectResult>().Which.StatusCode.Should().Be(400);
    }
}
