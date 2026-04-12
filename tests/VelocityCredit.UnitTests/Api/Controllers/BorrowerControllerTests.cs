using FluentAssertions;
using MediatR;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Logging;
using Moq;
using VelocityCredit.Api.Controllers;
using Xunit;
using VelocityCredit.Application.Common;
using VelocityCredit.Application.Lending.Commands.Borrower;
using VelocityCredit.Application.Lending.Queries.Borrower;
using VelocityCredit.Contracts.Common;
using VelocityCredit.Contracts.Lending;
using VelocityCredit.Domain.Enums;

namespace VelocityCredit.UnitTests.Api.Controllers;

/// <summary>
/// Unit tests for <see cref="BorrowerController"/>.
/// Verifies HTTP status code routing based on mediator results.
/// </summary>
public sealed class BorrowerControllerTests
{
    private readonly Mock<IMediator> _mediator = new();
    private readonly Mock<ILogger<BorrowerController>> _logger = new();
    private readonly BorrowerController _sut;

    public BorrowerControllerTests()
    {
        _sut = new BorrowerController(_mediator.Object, _logger.Object);
    }

    // ── GetProfile ────────────────────────────────────────────────────────────

    [Fact]
    public async Task GetProfile_WhenProfileExists_Returns200WithProfile()
    {
        var profile = new BorrowerProfileDto { Id = Guid.NewGuid() };
        _mediator.Setup(m => m.Send(It.IsAny<GetBorrowerProfileQuery>(), It.IsAny<CancellationToken>()))
                 .ReturnsAsync(profile);

        var result = await _sut.GetProfile(CancellationToken.None);

        var ok = result.Should().BeOfType<OkObjectResult>().Subject;
        ok.StatusCode.Should().Be(200);
        var body = ok.Value.Should().BeOfType<ApiResponse<BorrowerProfileDto>>().Subject;
        body.Data.Should().Be(profile);
        body.Success.Should().BeTrue();
    }

    [Fact]
    public async Task GetProfile_WhenProfileNotFound_Returns404()
    {
        _mediator.Setup(m => m.Send(It.IsAny<GetBorrowerProfileQuery>(), It.IsAny<CancellationToken>()))
                 .ReturnsAsync((BorrowerProfileDto?)null);

        var result = await _sut.GetProfile(CancellationToken.None);

        result.Should().BeOfType<NotFoundObjectResult>()
              .Which.StatusCode.Should().Be(404);
    }

    // ── CreateProfile ─────────────────────────────────────────────────────────

    [Fact]
    public async Task CreateProfile_WhenSucceeds_Returns201WithCreatedProfile()
    {
        var profile = new BorrowerProfileDto { Id = Guid.NewGuid() };
        _mediator.Setup(m => m.Send(It.IsAny<CreateBorrowerProfileCommand>(), It.IsAny<CancellationToken>()))
                 .ReturnsAsync(Result<BorrowerProfileDto>.Success(profile));

        var result = await _sut.CreateProfile(BuildCreateRequest(), CancellationToken.None);

        var created = result.Should().BeOfType<CreatedAtActionResult>().Subject;
        created.StatusCode.Should().Be(201);
        var body = created.Value.Should().BeOfType<ApiResponse<BorrowerProfileDto>>().Subject;
        body.Data.Should().Be(profile);
        body.Success.Should().BeTrue();
    }

    [Fact]
    public async Task CreateProfile_WhenFails_Returns400WithErrorMessage()
    {
        const string errorMsg = "Profile already exists";
        _mediator.Setup(m => m.Send(It.IsAny<CreateBorrowerProfileCommand>(), It.IsAny<CancellationToken>()))
                 .ReturnsAsync(Result<BorrowerProfileDto>.Failure(errorMsg));

        var result = await _sut.CreateProfile(BuildCreateRequest(), CancellationToken.None);

        var bad = result.Should().BeOfType<BadRequestObjectResult>().Subject;
        bad.StatusCode.Should().Be(400);
        var body = bad.Value.Should().BeOfType<ApiResponse<object>>().Subject;
        body.Success.Should().BeFalse();
        body.Message.Should().Be(errorMsg);
    }

    // ── UpdateProfile ─────────────────────────────────────────────────────────

    [Fact]
    public async Task UpdateProfile_WhenSucceeds_Returns200WithUpdatedProfile()
    {
        var profile = new BorrowerProfileDto { Id = Guid.NewGuid() };
        _mediator.Setup(m => m.Send(It.IsAny<UpdateBorrowerProfileCommand>(), It.IsAny<CancellationToken>()))
                 .ReturnsAsync(Result<BorrowerProfileDto>.Success(profile));

        var result = await _sut.UpdateProfile(BuildUpdateRequest(), CancellationToken.None);

        var ok = result.Should().BeOfType<OkObjectResult>().Subject;
        ok.StatusCode.Should().Be(200);
        var body = ok.Value.Should().BeOfType<ApiResponse<BorrowerProfileDto>>().Subject;
        body.Data.Should().Be(profile);
    }

    [Fact]
    public async Task UpdateProfile_WhenFails_Returns400WithErrorMessage()
    {
        const string errorMsg = "Validation failed";
        _mediator.Setup(m => m.Send(It.IsAny<UpdateBorrowerProfileCommand>(), It.IsAny<CancellationToken>()))
                 .ReturnsAsync(Result<BorrowerProfileDto>.Failure(errorMsg));

        var result = await _sut.UpdateProfile(BuildUpdateRequest(), CancellationToken.None);

        var bad = result.Should().BeOfType<BadRequestObjectResult>().Subject;
        bad.StatusCode.Should().Be(400);
        var body = bad.Value.Should().BeOfType<ApiResponse<object>>().Subject;
        body.Message.Should().Be(errorMsg);
    }

    // ── SubmitKyc ─────────────────────────────────────────────────────────────

    [Fact]
    public async Task SubmitKyc_WhenSucceeds_Returns200WithProfile()
    {
        var profile = new BorrowerProfileDto { Id = Guid.NewGuid() };
        _mediator.Setup(m => m.Send(It.IsAny<SubmitKycCommand>(), It.IsAny<CancellationToken>()))
                 .ReturnsAsync(Result<BorrowerProfileDto>.Success(profile));

        var result = await _sut.SubmitKyc(CancellationToken.None);

        var ok = result.Should().BeOfType<OkObjectResult>().Subject;
        ok.StatusCode.Should().Be(200);
        var body = ok.Value.Should().BeOfType<ApiResponse<BorrowerProfileDto>>().Subject;
        body.Data.Should().Be(profile);
    }

    [Fact]
    public async Task SubmitKyc_WhenAlreadySubmitted_Returns400()
    {
        _mediator.Setup(m => m.Send(It.IsAny<SubmitKycCommand>(), It.IsAny<CancellationToken>()))
                 .ReturnsAsync(Result<BorrowerProfileDto>.Failure("KYC already submitted"));

        var result = await _sut.SubmitKyc(CancellationToken.None);

        result.Should().BeOfType<BadRequestObjectResult>().Which.StatusCode.Should().Be(400);
    }

    // ── Helpers ───────────────────────────────────────────────────────────────

    private static CreateBorrowerProfileRequest BuildCreateRequest() => new()
    {
        FirstName = "Raj",
        LastName = "Kumar",
        DateOfBirth = new DateOnly(1990, 1, 1),
        Gender = Gender.Male,
        PanNumber = "ABCDE1234F",
        AadhaarNumber = "123456789012",
        PhoneNumber = "9999999999",
        Email = "raj@example.com",
        AddressLine1 = "123 Main St",
        City = "Mumbai",
        State = "Maharashtra",
        PinCode = "400001",
        EmploymentType = EmploymentType.Salaried,
        MonthlyIncome = 50000m
    };

    private static UpdateBorrowerProfileRequest BuildUpdateRequest() => new()
    {
        FirstName = "Raj",
        LastName = "Kumar",
        DateOfBirth = new DateOnly(1990, 1, 1),
        Gender = Gender.Male,
        PhoneNumber = "9999999999",
        Email = "raj@example.com",
        AddressLine1 = "123 Main St",
        City = "Mumbai",
        State = "Maharashtra",
        PinCode = "400001",
        EmploymentType = EmploymentType.Salaried,
        MonthlyIncome = 50000m,
        RowVersion = [1, 2, 3, 4, 5, 6, 7, 8]
    };
}
