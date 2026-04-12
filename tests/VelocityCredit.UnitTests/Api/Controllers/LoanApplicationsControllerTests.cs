using FluentAssertions;
using MediatR;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Logging;
using Moq;
using VelocityCredit.Api.Controllers;
using Xunit;
using VelocityCredit.Application.Common;
using VelocityCredit.Application.Lending.Commands.Guarantor;
using VelocityCredit.Application.Lending.Commands.LoanApplication;
using VelocityCredit.Application.Lending.Queries.LoanApplication;
using VelocityCredit.Contracts.Common;
using VelocityCredit.Contracts.Lending;
using VelocityCredit.Domain.Enums;

namespace VelocityCredit.UnitTests.Api.Controllers;

/// <summary>
/// Unit tests for <see cref="LoanApplicationsController"/>.
/// Covers all 8 endpoints: GetMyApplications, GetApplication, CreateApplication,
/// SaveStep, SubmitApplication, CancelApplication, AddGuarantor, RemoveGuarantor.
/// </summary>
public sealed class LoanApplicationsControllerTests
{
    private readonly Mock<IMediator> _mediator = new();
    private readonly Mock<ILogger<LoanApplicationsController>> _logger = new();
    private readonly LoanApplicationsController _sut;

    public LoanApplicationsControllerTests()
    {
        _sut = new LoanApplicationsController(_mediator.Object, _logger.Object);
    }

    // ── GetMyApplications ─────────────────────────────────────────────────────

    [Fact]
    public async Task GetMyApplications_Returns200WithPagedList()
    {
        var paged = PagedResult<LoanApplicationSummaryDto>.Create(
            [new LoanApplicationSummaryDto { Id = Guid.NewGuid() }], 1, 20, 1);

        _mediator.Setup(m => m.Send(It.IsAny<GetMyApplicationsQuery>(), It.IsAny<CancellationToken>()))
                 .ReturnsAsync(paged);

        var result = await _sut.GetMyApplications(null, 1, 20, CancellationToken.None);

        var ok = result.Should().BeOfType<OkObjectResult>().Subject;
        ok.StatusCode.Should().Be(200);
        var body = ok.Value.Should().BeOfType<ApiResponse<PagedResult<LoanApplicationSummaryDto>>>().Subject;
        body.Success.Should().BeTrue();
        body.Data.Should().Be(paged);
    }

    [Theory]
    [InlineData(0, 1)]
    [InlineData(-3, 1)]
    public async Task GetMyApplications_ClampsPageNumber(int rawPage, int expectedPage)
    {
        GetMyApplicationsQuery? captured = null;
        _mediator.Setup(m => m.Send(It.IsAny<GetMyApplicationsQuery>(), It.IsAny<CancellationToken>()))
                 .Callback<IRequest<PagedResult<LoanApplicationSummaryDto>>, CancellationToken>((q, _) =>
                     captured = (GetMyApplicationsQuery)q)
                 .ReturnsAsync(PagedResult<LoanApplicationSummaryDto>.Create([], 1, 20, 0));

        await _sut.GetMyApplications(null, rawPage, 20, CancellationToken.None);

        captured!.PageNumber.Should().Be(expectedPage);
    }

    // ── GetApplication ────────────────────────────────────────────────────────

    [Fact]
    public async Task GetApplication_WhenFound_Returns200()
    {
        var appId = Guid.NewGuid();
        var detail = new LoanApplicationDetailDto { Id = appId };
        _mediator.Setup(m => m.Send(It.IsAny<GetLoanApplicationByIdQuery>(), It.IsAny<CancellationToken>()))
                 .ReturnsAsync(detail);

        var result = await _sut.GetApplication(appId, CancellationToken.None);

        var ok = result.Should().BeOfType<OkObjectResult>().Subject;
        ok.StatusCode.Should().Be(200);
        var body = ok.Value.Should().BeOfType<ApiResponse<LoanApplicationDetailDto>>().Subject;
        body.Data.Should().Be(detail);
    }

    [Fact]
    public async Task GetApplication_WhenNotFound_Returns404()
    {
        _mediator.Setup(m => m.Send(It.IsAny<GetLoanApplicationByIdQuery>(), It.IsAny<CancellationToken>()))
                 .ReturnsAsync((LoanApplicationDetailDto?)null);

        var result = await _sut.GetApplication(Guid.NewGuid(), CancellationToken.None);

        result.Should().BeOfType<NotFoundObjectResult>().Which.StatusCode.Should().Be(404);
    }

    // ── CreateApplication ─────────────────────────────────────────────────────

    [Fact]
    public async Task CreateApplication_WhenSucceeds_Returns201()
    {
        var detail = new LoanApplicationDetailDto { Id = Guid.NewGuid() };
        _mediator.Setup(m => m.Send(It.IsAny<CreateLoanApplicationCommand>(), It.IsAny<CancellationToken>()))
                 .ReturnsAsync(Result<LoanApplicationDetailDto>.Success(detail));

        var request = new CreateLoanApplicationRequest
        {
            LoanProductId = Guid.NewGuid(),
            RequestedAmount = 100000m,
            RequestedTenureMonths = 12,
            Purpose = "Home renovation"
        };

        var result = await _sut.CreateApplication(request, CancellationToken.None);

        var created = result.Should().BeOfType<CreatedAtActionResult>().Subject;
        created.StatusCode.Should().Be(201);
        var body = created.Value.Should().BeOfType<ApiResponse<LoanApplicationDetailDto>>().Subject;
        body.Data.Should().Be(detail);
    }

    [Fact]
    public async Task CreateApplication_WhenFails_Returns400()
    {
        _mediator.Setup(m => m.Send(It.IsAny<CreateLoanApplicationCommand>(), It.IsAny<CancellationToken>()))
                 .ReturnsAsync(Result<LoanApplicationDetailDto>.Failure("KYC not verified"));

        var request = new CreateLoanApplicationRequest { LoanProductId = Guid.NewGuid() };

        var result = await _sut.CreateApplication(request, CancellationToken.None);

        var bad = result.Should().BeOfType<BadRequestObjectResult>().Subject;
        bad.StatusCode.Should().Be(400);
        var body = bad.Value.Should().BeOfType<ApiResponse<object>>().Subject;
        body.Message.Should().Be("KYC not verified");
    }

    // ── SaveStep ──────────────────────────────────────────────────────────────

    [Fact]
    public async Task SaveStep_WhenSucceeds_Returns200()
    {
        var detail = new LoanApplicationDetailDto { Id = Guid.NewGuid() };
        _mediator.Setup(m => m.Send(It.IsAny<UpdateApplicationStepCommand>(), It.IsAny<CancellationToken>()))
                 .ReturnsAsync(Result<LoanApplicationDetailDto>.Success(detail));

        var request = new UpdateApplicationStepRequest { StepNumber = 2, StepData = "{}" };
        var result = await _sut.SaveStep(detail.Id, request, CancellationToken.None);

        var ok = result.Should().BeOfType<OkObjectResult>().Subject;
        ok.StatusCode.Should().Be(200);
    }

    [Fact]
    public async Task SaveStep_WhenFails_Returns400()
    {
        _mediator.Setup(m => m.Send(It.IsAny<UpdateApplicationStepCommand>(), It.IsAny<CancellationToken>()))
                 .ReturnsAsync(Result<LoanApplicationDetailDto>.Failure("Application not in Draft status"));

        var request = new UpdateApplicationStepRequest { StepNumber = 1, StepData = "{}" };
        var result = await _sut.SaveStep(Guid.NewGuid(), request, CancellationToken.None);

        result.Should().BeOfType<BadRequestObjectResult>().Which.StatusCode.Should().Be(400);
    }

    // ── SubmitApplication ─────────────────────────────────────────────────────

    [Fact]
    public async Task SubmitApplication_WhenSucceeds_Returns200()
    {
        var detail = new LoanApplicationDetailDto { Id = Guid.NewGuid() };
        _mediator.Setup(m => m.Send(It.IsAny<SubmitLoanApplicationCommand>(), It.IsAny<CancellationToken>()))
                 .ReturnsAsync(Result<LoanApplicationDetailDto>.Success(detail));

        var result = await _sut.SubmitApplication(detail.Id, CancellationToken.None);

        var ok = result.Should().BeOfType<OkObjectResult>().Subject;
        ok.StatusCode.Should().Be(200);
    }

    [Fact]
    public async Task SubmitApplication_WhenFails_Returns400()
    {
        _mediator.Setup(m => m.Send(It.IsAny<SubmitLoanApplicationCommand>(), It.IsAny<CancellationToken>()))
                 .ReturnsAsync(Result<LoanApplicationDetailDto>.Failure("Missing required documents"));

        var result = await _sut.SubmitApplication(Guid.NewGuid(), CancellationToken.None);

        result.Should().BeOfType<BadRequestObjectResult>().Which.StatusCode.Should().Be(400);
    }

    // ── CancelApplication ─────────────────────────────────────────────────────

    [Fact]
    public async Task CancelApplication_WhenSucceeds_Returns200()
    {
        var detail = new LoanApplicationDetailDto { Id = Guid.NewGuid() };
        _mediator.Setup(m => m.Send(It.IsAny<CancelLoanApplicationCommand>(), It.IsAny<CancellationToken>()))
                 .ReturnsAsync(Result<LoanApplicationDetailDto>.Success(detail));

        var request = new CancelApplicationRequest { CancellationReason = "Changed my mind" };
        var result = await _sut.CancelApplication(detail.Id, request, CancellationToken.None);

        var ok = result.Should().BeOfType<OkObjectResult>().Subject;
        ok.StatusCode.Should().Be(200);
    }

    [Fact]
    public async Task CancelApplication_WhenFails_Returns400()
    {
        _mediator.Setup(m => m.Send(It.IsAny<CancelLoanApplicationCommand>(), It.IsAny<CancellationToken>()))
                 .ReturnsAsync(Result<LoanApplicationDetailDto>.Failure("Cannot cancel a disbursed loan"));

        var request = new CancelApplicationRequest();
        var result = await _sut.CancelApplication(Guid.NewGuid(), request, CancellationToken.None);

        result.Should().BeOfType<BadRequestObjectResult>().Which.StatusCode.Should().Be(400);
    }

    // ── AddGuarantor ──────────────────────────────────────────────────────────

    [Fact]
    public async Task AddGuarantor_WhenSucceeds_Returns201WithGuarantor()
    {
        var guarantor = new GuarantorDto { Id = Guid.NewGuid(), Name = "Priya Singh" };
        _mediator.Setup(m => m.Send(It.IsAny<AddGuarantorCommand>(), It.IsAny<CancellationToken>()))
                 .ReturnsAsync(Result<GuarantorDto>.Success(guarantor));

        var request = new AddGuarantorRequest
        {
            Name = "Priya Singh",
            Relationship = "Spouse",
            PhoneNumber = "8888888888"
        };

        var result = await _sut.AddGuarantor(Guid.NewGuid(), request, CancellationToken.None);

        var statusResult = result.Should().BeOfType<ObjectResult>().Subject;
        statusResult.StatusCode.Should().Be(StatusCodes.Status201Created);
        var body = statusResult.Value.Should().BeOfType<ApiResponse<GuarantorDto>>().Subject;
        body.Data.Should().Be(guarantor);
    }

    [Fact]
    public async Task AddGuarantor_WhenFails_Returns400()
    {
        _mediator.Setup(m => m.Send(It.IsAny<AddGuarantorCommand>(), It.IsAny<CancellationToken>()))
                 .ReturnsAsync(Result<GuarantorDto>.Failure("Maximum guarantors reached"));

        var request = new AddGuarantorRequest { Name = "Test", Relationship = "Friend", PhoneNumber = "9999999999" };
        var result = await _sut.AddGuarantor(Guid.NewGuid(), request, CancellationToken.None);

        result.Should().BeOfType<BadRequestObjectResult>().Which.StatusCode.Should().Be(400);
    }

    // ── RemoveGuarantor ───────────────────────────────────────────────────────

    [Fact]
    public async Task RemoveGuarantor_WhenSucceeds_Returns200()
    {
        _mediator.Setup(m => m.Send(It.IsAny<RemoveGuarantorCommand>(), It.IsAny<CancellationToken>()))
                 .ReturnsAsync(Result<bool>.Success(true));

        var result = await _sut.RemoveGuarantor(Guid.NewGuid(), Guid.NewGuid(), CancellationToken.None);

        var ok = result.Should().BeOfType<OkObjectResult>().Subject;
        ok.StatusCode.Should().Be(200);
    }

    [Fact]
    public async Task RemoveGuarantor_WhenFails_Returns400()
    {
        _mediator.Setup(m => m.Send(It.IsAny<RemoveGuarantorCommand>(), It.IsAny<CancellationToken>()))
                 .ReturnsAsync(Result<bool>.Failure("Guarantor not found"));

        var result = await _sut.RemoveGuarantor(Guid.NewGuid(), Guid.NewGuid(), CancellationToken.None);

        result.Should().BeOfType<BadRequestObjectResult>().Which.StatusCode.Should().Be(400);
    }
}
