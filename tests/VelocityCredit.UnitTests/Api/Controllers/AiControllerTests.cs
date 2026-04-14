using FluentAssertions;
using MediatR;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Logging;
using Moq;
using VelocityCredit.Api.Controllers;
using VelocityCredit.Application.AI.Commands.DismissAnomalyAlert;
using VelocityCredit.Application.AI.Queries.GetAnomalyAlerts;
using VelocityCredit.Application.AI.Queries.GetCreditAssessment;
using VelocityCredit.Application.AI.Queries.GetCreditScore;
using VelocityCredit.Application.AI.Queries.GetFinancialHealth;
using VelocityCredit.Application.AI.Queries.GetLoanRecommendations;
using VelocityCredit.Application.Common;
using VelocityCredit.Contracts.AI;
using VelocityCredit.Contracts.Common;
using Xunit;

namespace VelocityCredit.UnitTests.Api.Controllers;

/// <summary>
/// Unit tests for <see cref="AiController"/>.
/// Covers credit scoring, assessment retrieval, recommendations,
/// anomaly alerts, dismissal, and financial health endpoints.
/// </summary>
public sealed class AiControllerTests
{
    private readonly Mock<IMediator> _mediator = new();
    private readonly Mock<ILogger<AiController>> _logger = new();
    private readonly AiController _sut;

    public AiControllerTests()
    {
        _sut = new AiController(_mediator.Object, _logger.Object);
    }

    // ── GetCreditScore ────────────────────────────────────────────────────────

    [Fact]
    public async Task GetCreditScore_WhenSucceeds_Returns200()
    {
        var dto = new CreditScoreResponseDto
        {
            AssessmentId = Guid.NewGuid(),
            VelocityScore = 742,
            RiskLevel = "Low"
        };
        _mediator.Setup(m => m.Send(It.IsAny<GetCreditScoreQuery>(), It.IsAny<CancellationToken>()))
                 .ReturnsAsync(Result<CreditScoreResponseDto>.Success(dto));

        var request = new GetCreditScoreRequest
        {
            BorrowerId = Guid.NewGuid(),
            LoanProductId = Guid.NewGuid(),
            LoanAmount = 500_000,
            TenureMonths = 24,
            ProposedEmi = 23_537
        };
        var result = await _sut.GetCreditScore(request, CancellationToken.None);

        var ok = result.Should().BeOfType<OkObjectResult>().Subject;
        ok.StatusCode.Should().Be(200);
        var body = ok.Value.Should().BeOfType<ApiResponse<CreditScoreResponseDto>>().Subject;
        body.Success.Should().BeTrue();
        body.Data!.VelocityScore.Should().Be(742);
    }

    [Fact]
    public async Task GetCreditScore_WhenFails_Returns400()
    {
        _mediator.Setup(m => m.Send(It.IsAny<GetCreditScoreQuery>(), It.IsAny<CancellationToken>()))
                 .ReturnsAsync(Result<CreditScoreResponseDto>.Failure("Borrower not found."));

        var request = new GetCreditScoreRequest { BorrowerId = Guid.NewGuid() };
        var result = await _sut.GetCreditScore(request, CancellationToken.None);

        var bad = result.Should().BeOfType<BadRequestObjectResult>().Subject;
        var body = bad.Value.Should().BeOfType<ApiResponse<object>>().Subject;
        body.Success.Should().BeFalse();
        body.Message.Should().Contain("Borrower not found");
    }

    // ── GetCreditAssessmentByBorrower ─────────────────────────────────────────

    [Fact]
    public async Task GetCreditAssessmentByBorrower_WhenExists_Returns200()
    {
        var dto = new CreditAssessmentDto { Id = Guid.NewGuid(), VelocityScore = 800 };
        _mediator.Setup(m => m.Send(It.IsAny<GetCreditAssessmentQuery>(), It.IsAny<CancellationToken>()))
                 .ReturnsAsync(Result<CreditAssessmentDto?>.Success(dto));

        var result = await _sut.GetCreditAssessmentByBorrower(Guid.NewGuid(), CancellationToken.None);

        var ok = result.Should().BeOfType<OkObjectResult>().Subject;
        var body = ok.Value.Should().BeOfType<ApiResponse<CreditAssessmentDto>>().Subject;
        body.Data!.VelocityScore.Should().Be(800);
    }

    [Fact]
    public async Task GetCreditAssessmentByBorrower_WhenNotFound_Returns404()
    {
        _mediator.Setup(m => m.Send(It.IsAny<GetCreditAssessmentQuery>(), It.IsAny<CancellationToken>()))
                 .ReturnsAsync(Result<CreditAssessmentDto?>.Success(null));

        var result = await _sut.GetCreditAssessmentByBorrower(Guid.NewGuid(), CancellationToken.None);

        result.Should().BeOfType<NotFoundObjectResult>();
    }

    // ── GetCreditAssessmentByApplication ──────────────────────────────────────

    [Fact]
    public async Task GetCreditAssessmentByApplication_WhenExists_Returns200()
    {
        var dto = new CreditAssessmentDto { Id = Guid.NewGuid() };
        _mediator.Setup(m => m.Send(It.IsAny<GetCreditAssessmentQuery>(), It.IsAny<CancellationToken>()))
                 .ReturnsAsync(Result<CreditAssessmentDto?>.Success(dto));

        var result = await _sut.GetCreditAssessmentByApplication(Guid.NewGuid(), CancellationToken.None);

        result.Should().BeOfType<OkObjectResult>();
    }

    [Fact]
    public async Task GetCreditAssessmentByApplication_WhenNotFound_Returns404()
    {
        _mediator.Setup(m => m.Send(It.IsAny<GetCreditAssessmentQuery>(), It.IsAny<CancellationToken>()))
                 .ReturnsAsync(Result<CreditAssessmentDto?>.Success(null));

        var result = await _sut.GetCreditAssessmentByApplication(Guid.NewGuid(), CancellationToken.None);

        result.Should().BeOfType<NotFoundObjectResult>();
    }

    // ── GetRecommendations ────────────────────────────────────────────────────

    [Fact]
    public async Task GetRecommendations_WhenSucceeds_Returns200()
    {
        var dto = new LoanRecommendationResponseDto { BorrowerId = Guid.NewGuid() };
        _mediator.Setup(m => m.Send(It.IsAny<GetLoanRecommendationsQuery>(), It.IsAny<CancellationToken>()))
                 .ReturnsAsync(Result<LoanRecommendationResponseDto>.Success(dto));

        var result = await _sut.GetRecommendations(Guid.NewGuid(), CancellationToken.None);

        result.Should().BeOfType<OkObjectResult>();
    }

    [Fact]
    public async Task GetRecommendations_WhenFails_Returns400()
    {
        _mediator.Setup(m => m.Send(It.IsAny<GetLoanRecommendationsQuery>(), It.IsAny<CancellationToken>()))
                 .ReturnsAsync(Result<LoanRecommendationResponseDto>.Failure("Borrower not found."));

        var result = await _sut.GetRecommendations(Guid.NewGuid(), CancellationToken.None);

        result.Should().BeOfType<BadRequestObjectResult>();
    }

    // ── GetAnomalyAlerts ──────────────────────────────────────────────────────

    [Fact]
    public async Task GetAnomalyAlerts_WhenSucceeds_Returns200()
    {
        _mediator.Setup(m => m.Send(It.IsAny<GetAnomalyAlertsQuery>(), It.IsAny<CancellationToken>()))
                 .ReturnsAsync(Result<List<AnomalyAlertDto>>.Success([]));

        var result = await _sut.GetAnomalyAlerts(Guid.NewGuid());

        result.Should().BeOfType<OkObjectResult>();
    }

    [Theory]
    [InlineData(0, 1)]
    [InlineData(-1, 1)]
    public async Task GetAnomalyAlerts_ClampsPageNumber(int rawPage, int expectedPage)
    {
        GetAnomalyAlertsQuery? captured = null;
        _mediator.Setup(m => m.Send(It.IsAny<GetAnomalyAlertsQuery>(), It.IsAny<CancellationToken>()))
                 .Callback<IRequest<Result<List<AnomalyAlertDto>>>, CancellationToken>((q, _) =>
                     captured = (GetAnomalyAlertsQuery)q)
                 .ReturnsAsync(Result<List<AnomalyAlertDto>>.Success([]));

        await _sut.GetAnomalyAlerts(Guid.NewGuid(), page: rawPage);

        captured.Should().NotBeNull();
        captured!.Page.Should().Be(expectedPage);
    }

    // ── DismissAnomalyAlert ───────────────────────────────────────────────────

    [Fact]
    public async Task DismissAnomalyAlert_WhenSucceeds_Returns200()
    {
        _mediator.Setup(m => m.Send(It.IsAny<DismissAnomalyAlertCommand>(), It.IsAny<CancellationToken>()))
                 .ReturnsAsync(Result.Success());

        var request = new DismissAnomalyAlertRequest { DismissalReason = "False positive" };
        var result = await _sut.DismissAnomalyAlert(Guid.NewGuid(), request, CancellationToken.None);

        result.Should().BeOfType<OkObjectResult>();
    }

    [Fact]
    public async Task DismissAnomalyAlert_WhenFails_Returns400()
    {
        _mediator.Setup(m => m.Send(It.IsAny<DismissAnomalyAlertCommand>(), It.IsAny<CancellationToken>()))
                 .ReturnsAsync(Result.Failure("Alert not found."));

        var request = new DismissAnomalyAlertRequest { DismissalReason = "test" };
        var result = await _sut.DismissAnomalyAlert(Guid.NewGuid(), request, CancellationToken.None);

        result.Should().BeOfType<BadRequestObjectResult>();
    }

    // ── GetFinancialHealth ────────────────────────────────────────────────────

    [Fact]
    public async Task GetFinancialHealth_WhenSucceeds_Returns200()
    {
        var dto = new FinancialHealthResponseDto { BorrowerId = Guid.NewGuid(), HealthScore = 62 };
        _mediator.Setup(m => m.Send(It.IsAny<GetFinancialHealthQuery>(), It.IsAny<CancellationToken>()))
                 .ReturnsAsync(Result<FinancialHealthResponseDto>.Success(dto));

        var result = await _sut.GetFinancialHealth(Guid.NewGuid(), CancellationToken.None);

        var ok = result.Should().BeOfType<OkObjectResult>().Subject;
        var body = ok.Value.Should().BeOfType<ApiResponse<FinancialHealthResponseDto>>().Subject;
        body.Data!.HealthScore.Should().Be(62);
    }

    [Fact]
    public async Task GetFinancialHealth_WhenFails_Returns400()
    {
        _mediator.Setup(m => m.Send(It.IsAny<GetFinancialHealthQuery>(), It.IsAny<CancellationToken>()))
                 .ReturnsAsync(Result<FinancialHealthResponseDto>.Failure("Borrower not found."));

        var result = await _sut.GetFinancialHealth(Guid.NewGuid(), CancellationToken.None);

        result.Should().BeOfType<BadRequestObjectResult>();
    }
}
