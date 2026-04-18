using FluentAssertions;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using VelocityCredit.Application.Abstractions;
using VelocityCredit.Application.Abstractions.Repositories.Lending;
using VelocityCredit.Application.Admin.Commands.Application;
using VelocityCredit.Domain.Entities.Lending;
using VelocityCredit.Domain.Enums;
using VelocityCredit.UnitTests.TestHelpers.Builders;
using VelocityCredit.UnitTests.TestHelpers.Fixtures;
using Xunit;

namespace VelocityCredit.UnitTests.Application.Admin.Commands.Application;

/// <summary>
/// Unit tests covering the per-item outcome surfacing and
/// <see cref="ApplicationDecision.ApproveWithConditions"/> propagation added in
/// response to review feedback on the original batch-review handler.
/// </summary>
[Trait("Category", "Unit")]
[Trait("Feature", "ApplicationReview")]
public class BatchReviewApplicationsCommandHandlerTests
{
    private static LoanApplication CreateUnderReview(Guid? id = null)
        => new LoanApplicationBuilder()
            .WithId(id ?? Guid.NewGuid())
            .WithStatus(ApplicationStatus.UnderReview)
            .Build();

    private static (BatchReviewApplicationsCommandHandler sut,
                    CommandHandlerTestFixture<BatchReviewApplicationsCommandHandler> fx,
                    Mock<ILoanApplicationRepository> appRepo)
        BuildSut(IEnumerable<LoanApplication> existingApplications)
    {
        var adminId = Guid.NewGuid();
        var fx = new CommandHandlerTestFixture<BatchReviewApplicationsCommandHandler>()
            .WithAuthenticatedUser(adminId);

        var byId = existingApplications.ToDictionary(a => a.Id);

        var appRepo = new Mock<ILoanApplicationRepository>();
        appRepo.Setup(r => r.GetByIdAsync(It.IsAny<Guid>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((Guid id, CancellationToken _) => byId.TryGetValue(id, out var a) ? a : null);
        appRepo.Setup(r => r.UpdateAsync(
                It.IsAny<LoanApplication>(),
                It.IsAny<byte[]>(),
                It.IsAny<CancellationToken>()))
            .Returns(Task.CompletedTask);

        var historyRepo = new Mock<IApplicationStatusHistoryRepository>();
        historyRepo.Setup(r => r.AddAsync(
                It.IsAny<ApplicationStatusHistory>(),
                It.IsAny<CancellationToken>()))
            .Returns(Task.CompletedTask);

        fx.MockUnitOfWork.Setup(u => u.LoanApplications).Returns(appRepo.Object);
        fx.MockUnitOfWork.Setup(u => u.ApplicationStatusHistory).Returns(historyRepo.Object);
        fx.MockUnitOfWork.Setup(u => u.SaveChangesAsync(It.IsAny<CancellationToken>())).ReturnsAsync(1);

        var sut = new BatchReviewApplicationsCommandHandler(
            fx.MockUnitOfWork.Object,
            fx.MockCurrentUser.Object,
            NullLogger<BatchReviewApplicationsCommandHandler>.Instance);

        return (sut, fx, appRepo);
    }

    [Fact]
    public async Task Handle_EmptyItems_ReturnsFailure()
    {
        var (sut, _, _) = BuildSut([]);

        var result = await sut.Handle(
            new BatchReviewApplicationsCommand([]),
            CancellationToken.None);

        result.IsSuccess.Should().BeFalse();
    }

    [Fact]
    public async Task Handle_ApproveBatch_ReturnsPerItemSuccess()
    {
        var app1 = CreateUnderReview();
        var app2 = CreateUnderReview();
        var (sut, _, _) = BuildSut([app1, app2]);

        var items = new List<BatchReviewItem>
        {
            new(app1.Id, ApplicationDecision.Approve, Reason: null, Notes: "ok"),
            new(app2.Id, ApplicationDecision.Approve, Reason: null, Notes: "ok"),
        };

        var result = await sut.Handle(new BatchReviewApplicationsCommand(items), CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        result.Value!.TotalRequested.Should().Be(2);
        result.Value!.Succeeded.Should().Be(2);
        result.Value!.Failed.Should().Be(0);
        result.Value!.Results.Should().OnlyContain(r => r.Success);
    }

    [Fact]
    public async Task Handle_ApproveWithConditions_PropagatesConditionsToDomain()
    {
        var app = CreateUnderReview();
        var (sut, _, _) = BuildSut([app]);

        var items = new List<BatchReviewItem>
        {
            new(app.Id, ApplicationDecision.ApproveWithConditions,
                Reason: null, Notes: "ok", Conditions: "Pay-slip of last 3 months; Co-applicant guarantee"),
        };

        var result = await sut.Handle(new BatchReviewApplicationsCommand(items), CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        result.Value!.Succeeded.Should().Be(1);
        app.Status.Should().Be(ApplicationStatus.Approved);
        app.ApprovalConditions.Should().Be("Pay-slip of last 3 months; Co-applicant guarantee");
    }

    [Fact]
    public async Task Handle_ApproveWithConditions_MissingConditions_FailsItem()
    {
        var app = CreateUnderReview();
        var (sut, _, _) = BuildSut([app]);

        var items = new List<BatchReviewItem>
        {
            new(app.Id, ApplicationDecision.ApproveWithConditions, Reason: null, Notes: "ok", Conditions: null),
        };

        var result = await sut.Handle(new BatchReviewApplicationsCommand(items), CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        result.Value!.Succeeded.Should().Be(0);
        result.Value!.Failed.Should().Be(1);
        result.Value!.Results[0].Success.Should().BeFalse();
        result.Value!.Results[0].ErrorMessage.Should().Contain("Conditions");
        // Status MUST NOT have transitioned.
        app.Status.Should().Be(ApplicationStatus.UnderReview);
    }

    [Fact]
    public async Task Handle_MixedMissingAndPresent_ReportsPerItemOutcomes()
    {
        var app = CreateUnderReview();
        var missingId = Guid.NewGuid();
        var (sut, _, _) = BuildSut([app]);

        var items = new List<BatchReviewItem>
        {
            new(app.Id, ApplicationDecision.Approve, Reason: null, Notes: null),
            new(missingId, ApplicationDecision.Approve, Reason: null, Notes: null),
        };

        var result = await sut.Handle(new BatchReviewApplicationsCommand(items), CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        result.Value!.TotalRequested.Should().Be(2);
        result.Value!.Succeeded.Should().Be(1);
        result.Value!.Failed.Should().Be(1);
        var failed = result.Value!.Results.Single(r => r.ApplicationId == missingId);
        failed.Success.Should().BeFalse();
        failed.ErrorMessage.Should().NotBeNullOrWhiteSpace();
    }

    [Fact]
    public async Task Handle_RejectWithoutReason_FailsItem()
    {
        var app = CreateUnderReview();
        var (sut, _, _) = BuildSut([app]);

        var items = new List<BatchReviewItem>
        {
            new(app.Id, ApplicationDecision.Reject, Reason: null, Notes: "no reason"),
        };

        var result = await sut.Handle(new BatchReviewApplicationsCommand(items), CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        result.Value!.Failed.Should().Be(1);
        result.Value!.Results[0].ErrorMessage.Should().NotBeNullOrWhiteSpace();
    }
}
