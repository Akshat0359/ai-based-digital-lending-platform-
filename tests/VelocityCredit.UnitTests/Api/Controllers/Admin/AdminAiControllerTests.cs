using FluentAssertions;
using MediatR;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Logging;
using Moq;
using VelocityCredit.AdminApi.Controllers;
using VelocityCredit.Application.AI.Commands.DetectAnomalies;
using VelocityCredit.Application.AI.Commands.OverrideCreditAssessment;
using VelocityCredit.Application.AI.Queries.GetAdminCreditAssessment;
using VelocityCredit.Application.AI.Queries.GetAiDashboard;
using VelocityCredit.Application.AI.Queries.GetAllCreditAssessments;
using VelocityCredit.Application.Common;
using VelocityCredit.Contracts.AI;
using VelocityCredit.Contracts.Common;
using Xunit;

namespace VelocityCredit.UnitTests.Api.Controllers.Admin;

/// <summary>
/// Unit tests for <see cref="AdminAiController"/>.
/// Covers dashboard, credit score listing/detail/override, and anomaly detection.
/// </summary>
public sealed class AdminAiControllerTests
{
    private readonly Mock<IMediator> _mediator = new();
    private readonly Mock<ILogger<AdminAiController>> _logger = new();
    private readonly AdminAiController _sut;

    public AdminAiControllerTests()
    {
        _sut = new AdminAiController(_mediator.Object, _logger.Object);
    }

    // ── Dashboard ─────────────────────────────────────────────────────────────

    [Fact]
    public async Task GetDashboard_Returns200()
    {
        var dto = new AiDashboardResponseDto
        {
            Models = [new ModelStatusDto { Name = "credit_scoring", Status = "Active" }]
        };
        _mediator.Setup(m => m.Send(It.IsAny<GetAiDashboardQuery>(), It.IsAny<CancellationToken>()))
                 .ReturnsAsync(Result<AiDashboardResponseDto>.Success(dto));

        var result = await _sut.GetDashboard(CancellationToken.None);

        var ok = result.Should().BeOfType<OkObjectResult>().Subject;
        var body = ok.Value.Should().BeOfType<ApiResponse<AiDashboardResponseDto>>().Subject;
        body.Data!.Models.Should().HaveCount(1);
    }

    // ── GetAllCreditScores ────────────────────────────────────────────────────

    [Fact]
    public async Task GetAllCreditScores_Returns200()
    {
        var paged = PagedResult<CreditAssessmentDto>.Create(
            [new CreditAssessmentDto { Id = Guid.NewGuid() }], 1, 20, 1);
        _mediator.Setup(m => m.Send(It.IsAny<GetAllCreditAssessmentsQuery>(), It.IsAny<CancellationToken>()))
                 .ReturnsAsync(Result<PagedResult<CreditAssessmentDto>>.Success(paged));

        var result = await _sut.GetAllCreditScores();

        var ok = result.Should().BeOfType<OkObjectResult>().Subject;
        var body = ok.Value.Should().BeOfType<ApiResponse<PagedResult<CreditAssessmentDto>>>().Subject;
        body.Data!.TotalCount.Should().Be(1);
    }

    [Theory]
    [InlineData(0, 1)]
    [InlineData(-1, 1)]
    public async Task GetAllCreditScores_ClampsPageNumber(int rawPage, int expectedPage)
    {
        GetAllCreditAssessmentsQuery? captured = null;
        _mediator.Setup(m => m.Send(It.IsAny<GetAllCreditAssessmentsQuery>(), It.IsAny<CancellationToken>()))
                 .Callback<IRequest<Result<PagedResult<CreditAssessmentDto>>>, CancellationToken>((q, _) =>
                     captured = (GetAllCreditAssessmentsQuery)q)
                 .ReturnsAsync(Result<PagedResult<CreditAssessmentDto>>.Success(
                     PagedResult<CreditAssessmentDto>.Create([], 1, 20, 0)));

        await _sut.GetAllCreditScores(page: rawPage);

        captured.Should().NotBeNull();
        captured!.Page.Should().Be(expectedPage);
    }

    // ── GetCreditScore (single) ───────────────────────────────────────────────

    [Fact]
    public async Task GetCreditScore_WhenExists_Returns200()
    {
        var dto = new CreditAssessmentDto { Id = Guid.NewGuid() };
        _mediator.Setup(m => m.Send(It.IsAny<GetAdminCreditAssessmentQuery>(), It.IsAny<CancellationToken>()))
                 .ReturnsAsync(Result<CreditAssessmentDto?>.Success(dto));

        var result = await _sut.GetCreditScore(Guid.NewGuid(), CancellationToken.None);

        result.Should().BeOfType<OkObjectResult>();
    }

    [Fact]
    public async Task GetCreditScore_WhenNotFound_Returns404()
    {
        _mediator.Setup(m => m.Send(It.IsAny<GetAdminCreditAssessmentQuery>(), It.IsAny<CancellationToken>()))
                 .ReturnsAsync(Result<CreditAssessmentDto?>.Success(null));

        var result = await _sut.GetCreditScore(Guid.NewGuid(), CancellationToken.None);

        result.Should().BeOfType<NotFoundObjectResult>();
    }

    // ── OverrideCreditScore ───────────────────────────────────────────────────

    [Fact]
    public async Task OverrideCreditScore_WhenSucceeds_Returns200()
    {
        _mediator.Setup(m => m.Send(It.IsAny<OverrideCreditAssessmentCommand>(), It.IsAny<CancellationToken>()))
                 .ReturnsAsync(Result.Success());

        var request = new OverrideCreditAssessmentRequest
        {
            OverrideReason = "Long banking relationship history warrants lower risk",
            AdjustedRiskLevel = "Low",
            AdjustedVelocityScore = 800
        };
        var result = await _sut.OverrideCreditScore(Guid.NewGuid(), request, CancellationToken.None);

        result.Should().BeOfType<OkObjectResult>();
    }

    [Fact]
    public async Task OverrideCreditScore_WhenNotFound_Returns404()
    {
        _mediator.Setup(m => m.Send(It.IsAny<OverrideCreditAssessmentCommand>(), It.IsAny<CancellationToken>()))
                 .ReturnsAsync(Result.Failure("Credit assessment xyz not found."));

        var request = new OverrideCreditAssessmentRequest
        {
            OverrideReason = "Test override reason that is long enough",
            AdjustedRiskLevel = "Low",
            AdjustedVelocityScore = 800
        };
        var result = await _sut.OverrideCreditScore(Guid.NewGuid(), request, CancellationToken.None);

        result.Should().BeOfType<NotFoundObjectResult>();
    }

    [Fact]
    public async Task OverrideCreditScore_WhenValidationFails_Returns400()
    {
        _mediator.Setup(m => m.Send(It.IsAny<OverrideCreditAssessmentCommand>(), It.IsAny<CancellationToken>()))
                 .ReturnsAsync(Result.Failure("Override reason must be at least 20 characters."));

        var request = new OverrideCreditAssessmentRequest
        {
            OverrideReason = "Short",
            AdjustedRiskLevel = "Low",
            AdjustedVelocityScore = 800
        };
        var result = await _sut.OverrideCreditScore(Guid.NewGuid(), request, CancellationToken.None);

        result.Should().BeOfType<BadRequestObjectResult>();
    }

    // ── RunAnomalyDetection ───────────────────────────────────────────────────

    [Fact]
    public async Task RunAnomalyDetection_WhenSucceeds_Returns200()
    {
        var dto = new AnomalyDetectionResponseDto
        {
            BorrowerId = Guid.NewGuid(),
            AnomaliesDetected = 2
        };
        _mediator.Setup(m => m.Send(It.IsAny<DetectAnomaliesCommand>(), It.IsAny<CancellationToken>()))
                 .ReturnsAsync(Result<AnomalyDetectionResponseDto>.Success(dto));

        var request = new TriggerAnomalyDetectionRequest { BorrowerId = Guid.NewGuid() };
        var result = await _sut.RunAnomalyDetection(request, CancellationToken.None);

        var ok = result.Should().BeOfType<OkObjectResult>().Subject;
        var body = ok.Value.Should().BeOfType<ApiResponse<AnomalyDetectionResponseDto>>().Subject;
        body.Data!.AnomaliesDetected.Should().Be(2);
    }

    [Fact]
    public async Task RunAnomalyDetection_WhenFails_Returns400()
    {
        _mediator.Setup(m => m.Send(It.IsAny<DetectAnomaliesCommand>(), It.IsAny<CancellationToken>()))
                 .ReturnsAsync(Result<AnomalyDetectionResponseDto>.Failure("Borrower not found."));

        var request = new TriggerAnomalyDetectionRequest { BorrowerId = Guid.NewGuid() };
        var result = await _sut.RunAnomalyDetection(request, CancellationToken.None);

        result.Should().BeOfType<BadRequestObjectResult>();
    }
}
