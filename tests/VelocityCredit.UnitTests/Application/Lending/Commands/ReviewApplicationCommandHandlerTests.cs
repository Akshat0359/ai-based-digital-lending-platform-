using FluentAssertions;
using Microsoft.Extensions.Logging;
using Moq;
using VelocityCredit.Application.Abstractions;
using VelocityCredit.Application.Abstractions.Repositories.Lending;
using VelocityCredit.Application.Lending.Commands.LoanApplication;
using VelocityCredit.Domain.Enums;
using DomainLending = VelocityCredit.Domain.Entities.Lending;
using VelocityCredit.UnitTests.TestHelpers.Builders;
using VelocityCredit.UnitTests.TestHelpers.Fixtures;
using Xunit;

namespace VelocityCredit.UnitTests.Application.Lending.Commands;

[Trait("Category", "Unit")]
[Trait("Feature", "Lending")]
public class ReviewApplicationCommandHandlerTests
{
    // ── Helpers ───────────────────────────────────────────────────────────────

    private static ReviewApplicationCommandHandler BuildHandler(
        CommandHandlerTestFixture<ReviewApplicationCommandHandler> fixture)
        => fixture.WithHandlerFactory((uow, user, logger) =>
            new ReviewApplicationCommandHandler(uow, user, logger)).CreateHandler();

    private static ReviewApplicationCommand ApproveCommand(Guid appId) => new(
        ApplicationId: appId,
        Approve: true,
        ApprovedAmount: 100_000m,
        ApprovedTenureMonths: 24,
        Notes: "Looks good",
        ApprovalConditions: null,
        RejectionReason: null);

    private static ReviewApplicationCommand RejectCommand(Guid appId) => new(
        ApplicationId: appId,
        Approve: false,
        ApprovedAmount: null,
        ApprovedTenureMonths: null,
        Notes: null,
        ApprovalConditions: null,
        RejectionReason: "Low CIBIL score");

    // ── Happy Path: Approve ───────────────────────────────────────────────────

    [Fact]
    public async Task Handle_ApproveApplication_ReturnsSuccessWithApprovedStatus()
    {
        // Arrange
        var application = new LoanApplicationBuilder()
            .WithStatus(ApplicationStatus.UnderReview)
            .Build();
        application.Status = ApplicationStatus.UnderReview;

        var product = new LoanProductBuilder()
            .WithId(application.LoanProductId)
            .WithAmountRange(10_000m, 500_000m)
            .Build();
        application.LoanProduct = product;

        var fixture = SetupFixture(application);
        var handler = BuildHandler(fixture);

        // Act
        var result = await handler.Handle(ApproveCommand(application.Id), CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeTrue();
        result.Value!.Status.Should().Be(ApplicationStatus.Approved);
    }

    [Fact]
    public async Task Handle_ApproveApplication_SetsApprovedAmountOnDto()
    {
        var application = new LoanApplicationBuilder()
            .WithStatus(ApplicationStatus.UnderReview)
            .WithRequestedAmount(80_000m)
            .Build();
        application.Status = ApplicationStatus.UnderReview;

        var product = new LoanProductBuilder()
            .WithId(application.LoanProductId)
            .WithAmountRange(10_000m, 500_000m)
            .Build();
        application.LoanProduct = product;

        var fixture = SetupFixture(application);
        var command = ApproveCommand(application.Id) with { ApprovedAmount = 75_000m };

        var result = await BuildHandler(fixture).Handle(command, CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        result.Value!.ApprovedAmount.Should().Be(75_000m);
    }

    // ── Happy Path: Reject ────────────────────────────────────────────────────

    [Fact]
    public async Task Handle_RejectApplication_ReturnsSuccessWithRejectedStatus()
    {
        var application = new LoanApplicationBuilder()
            .WithStatus(ApplicationStatus.UnderReview)
            .Build();
        application.Status = ApplicationStatus.UnderReview;

        var fixture = SetupFixture(application);
        var result = await BuildHandler(fixture).Handle(RejectCommand(application.Id), CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        result.Value!.Status.Should().Be(ApplicationStatus.Rejected);
    }

    // ── Guard: Application not found ─────────────────────────────────────────

    [Fact]
    public async Task Handle_ApplicationNotFound_ReturnsFailure()
    {
        var fixture = new CommandHandlerTestFixture<ReviewApplicationCommandHandler>()
            .WithAuthenticatedUser(Guid.NewGuid());

        var mockAppRepo = new Mock<ILoanApplicationRepository>();
        mockAppRepo.Setup(r => r.GetByIdWithDetailsAsync(It.IsAny<Guid>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((DomainLending.LoanApplication?)null);
        fixture.MockUnitOfWork.Setup(u => u.LoanApplications).Returns(mockAppRepo.Object);

        var result = await BuildHandler(fixture).Handle(ApproveCommand(Guid.NewGuid()), CancellationToken.None);

        result.IsSuccess.Should().BeFalse();
        result.Error.Should().Contain("not found");
    }

    // ── Guard: Wrong status ───────────────────────────────────────────────────

    [Theory]
    [InlineData(ApplicationStatus.Draft)]
    [InlineData(ApplicationStatus.Submitted)]
    [InlineData(ApplicationStatus.Approved)]
    [InlineData(ApplicationStatus.Rejected)]
    public async Task Handle_ApplicationNotUnderReview_ReturnsFailure(ApplicationStatus status)
    {
        var application = new LoanApplicationBuilder().WithStatus(status).Build();
        var fixture = SetupFixture(application);

        var result = await BuildHandler(fixture).Handle(ApproveCommand(application.Id), CancellationToken.None);

        result.IsSuccess.Should().BeFalse();
    }

    // ── Guard: Reject without reason ─────────────────────────────────────────

    [Fact]
    public async Task Handle_RejectWithoutReason_ReturnsFailure()
    {
        var application = new LoanApplicationBuilder()
            .WithStatus(ApplicationStatus.UnderReview)
            .Build();
        application.Status = ApplicationStatus.UnderReview;

        var fixture = SetupFixture(application);

        var command = RejectCommand(application.Id) with { RejectionReason = null };
        var result  = await BuildHandler(fixture).Handle(command, CancellationToken.None);

        result.IsSuccess.Should().BeFalse();
        result.Error.Should().Contain("Rejection reason is required");
    }

    // ── Guard: Approved amount out of product bounds ──────────────────────────

    [Fact]
    public async Task Handle_ApprovedAmountExceedsProductMax_ReturnsFailure()
    {
        var application = new LoanApplicationBuilder()
            .WithStatus(ApplicationStatus.UnderReview)
            .Build();
        application.Status = ApplicationStatus.UnderReview;

        var product = new LoanProductBuilder()
            .WithId(application.LoanProductId)
            .WithAmountRange(10_000m, 200_000m) // max 2L
            .Build();
        application.LoanProduct = product;

        var fixture = SetupFixture(application);
        var command = ApproveCommand(application.Id) with { ApprovedAmount = 300_000m }; // exceeds max

        var result = await BuildHandler(fixture).Handle(command, CancellationToken.None);

        result.IsSuccess.Should().BeFalse();
        result.Error.Should().Contain("outside product bounds");
    }

    // ── Auth guard ────────────────────────────────────────────────────────────

    [Fact]
    public async Task Handle_UnauthenticatedUser_ThrowsUnauthorizedAccessException()
    {
        var fixture = new CommandHandlerTestFixture<ReviewApplicationCommandHandler>()
            .WithUnauthenticatedUser();

        var handler = BuildHandler(fixture);
        var act     = () => handler.Handle(ApproveCommand(Guid.NewGuid()), CancellationToken.None);

        await act.Should().ThrowAsync<UnauthorizedAccessException>();
    }

    // ── Repository interaction ────────────────────────────────────────────────

    [Fact]
    public async Task Handle_SuccessfulApproval_CallsUpdateAndSaveChanges()
    {
        var application = new LoanApplicationBuilder()
            .WithStatus(ApplicationStatus.UnderReview)
            .Build();
        application.Status = ApplicationStatus.UnderReview;

        var product = new LoanProductBuilder()
            .WithId(application.LoanProductId)
            .WithAmountRange(10_000m, 500_000m)
            .Build();
        application.LoanProduct = product;

        var fixture = SetupFixture(application);
        await BuildHandler(fixture).Handle(ApproveCommand(application.Id), CancellationToken.None);

        fixture.MockUnitOfWork.Verify(
            u => u.LoanApplications.UpdateAsync(
                It.IsAny<DomainLending.LoanApplication>(),
                It.IsAny<byte[]>(),
                It.IsAny<CancellationToken>()),
            Times.Once);
        fixture.MockUnitOfWork.Verify(u => u.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Once);
    }

    // ── Setup helper ──────────────────────────────────────────────────────────

    private static CommandHandlerTestFixture<ReviewApplicationCommandHandler> SetupFixture(
        DomainLending.LoanApplication application)

    {
        var fixture = new CommandHandlerTestFixture<ReviewApplicationCommandHandler>()
            .WithAuthenticatedUser(Guid.NewGuid());

        var mockAppRepo = new Mock<ILoanApplicationRepository>();
        mockAppRepo.Setup(r => r.GetByIdWithDetailsAsync(application.Id, It.IsAny<CancellationToken>()))
            .ReturnsAsync((DomainLending.LoanApplication?)application);
        mockAppRepo.Setup(r => r.UpdateAsync(
                It.IsAny<DomainLending.LoanApplication>(),
                It.IsAny<byte[]>(),
                It.IsAny<CancellationToken>()))
            .Returns(Task.CompletedTask);

        fixture.MockUnitOfWork.Setup(u => u.LoanApplications).Returns(mockAppRepo.Object);
        fixture.MockUnitOfWork.Setup(u => u.SaveChangesAsync(It.IsAny<CancellationToken>())).ReturnsAsync(1);

        return fixture;
    }
}
