using FluentAssertions;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using VelocityCredit.Application.Abstractions;
using VelocityCredit.Application.Abstractions.Repositories.AI;
using VelocityCredit.Application.Abstractions.Repositories.Lending;
using VelocityCredit.Domain.Entities.AI;
using VelocityCredit.Domain.Entities.Lending;
using VelocityCredit.Domain.Enums;
using VelocityCredit.Infrastructure.AI.Chatbot.Plugins;
using Xunit;

namespace VelocityCredit.UnitTests.Infrastructure.AI.Chatbot.Plugins;

[Trait("Category", "Unit")]
[Trait("Feature", "AI")]
[Trait("Component", "Chatbot")]
public class BorrowerProfilePluginTests
{
    private static ICurrentUser AuthedUser(Guid userId)
    {
        var cu = new Mock<ICurrentUser>();
        cu.SetupGet(x => x.IsAuthenticated).Returns(true);
        cu.SetupGet(x => x.UserId).Returns(userId.ToString());
        return cu.Object;
    }

    private static ICurrentUser Unauthenticated()
    {
        var cu = new Mock<ICurrentUser>();
        cu.SetupGet(x => x.IsAuthenticated).Returns(false);
        return cu.Object;
    }

    private static Borrower MakeBorrower(Guid userId, Guid? borrowerId = null) => new()
    {
        Id = borrowerId ?? Guid.NewGuid(),
        UserId = userId,
        FirstName = "Test",
        LastName = "Borrower",
        MonthlyIncome = 80_000m,
        ExistingEmiAmount = 12_000m,
        CibilScore = 740,
        DateOfBirth = new DateOnly(1992, 3, 15),
        EmploymentType = EmploymentType.Salaried,
        KycStatus = KycStatus.Verified,
    };

    private static (Mock<IUnitOfWork> Uow,
                    Mock<IBorrowerRepository> Borrowers,
                    Mock<ILoanRepository> Loans,
                    Mock<ILoanApplicationRepository> Applications,
                    Mock<ICreditAssessmentRepository> Assessments) BuildUow()
    {
        var borrowers = new Mock<IBorrowerRepository>();
        var loans = new Mock<ILoanRepository>();
        var applications = new Mock<ILoanApplicationRepository>();
        var assessments = new Mock<ICreditAssessmentRepository>();
        var uow = new Mock<IUnitOfWork>();
        uow.SetupGet(u => u.Borrowers).Returns(borrowers.Object);
        uow.SetupGet(u => u.Loans).Returns(loans.Object);
        uow.SetupGet(u => u.LoanApplications).Returns(applications.Object);
        uow.SetupGet(u => u.CreditAssessments).Returns(assessments.Object);
        return (uow, borrowers, loans, applications, assessments);
    }

    // ── Authentication guard ──────────────────────────────────────────────

    [Theory]
    [InlineData("profile")]
    [InlineData("applications")]
    [InlineData("active loans")]
    [InlineData("credit score")]
    public async Task Plugin_Unauthenticated_PromptsSignInAndDoesNotQueryRepos(string _)
    {
        var (uow, borrowers, loans, applications, assessments) = BuildUow();
        var sut = new BorrowerProfilePlugin(uow.Object, Unauthenticated(), NullLogger<BorrowerProfilePlugin>.Instance);

        (await sut.GetMyProfileSummaryAsync()).Should().Contain("sign in");
        (await sut.GetMyLoanApplicationsAsync()).Should().Contain("sign in");
        (await sut.GetMyActiveLoansAsync()).Should().Contain("sign in");
        (await sut.GetMyLatestCreditScoreAsync()).Should().Contain("sign in");

        // Critical: unauthenticated requests must never touch the repositories —
        // this is how we keep the LLM from leaking PII when a user id is missing.
        borrowers.VerifyNoOtherCalls();
        loans.VerifyNoOtherCalls();
        applications.VerifyNoOtherCalls();
        assessments.VerifyNoOtherCalls();
    }

    [Fact]
    public async Task GetMyProfileSummaryAsync_NoBorrowerProfile_PromptsKyc()
    {
        var userId = Guid.NewGuid();
        var (uow, borrowers, _, _, _) = BuildUow();
        borrowers.Setup(r => r.GetByUserIdAsync(userId, It.IsAny<CancellationToken>()))
            .ReturnsAsync((Borrower?)null);

        var sut = new BorrowerProfilePlugin(uow.Object, AuthedUser(userId), NullLogger<BorrowerProfilePlugin>.Instance);

        var result = await sut.GetMyProfileSummaryAsync();

        result.Should().Contain("KYC");
    }

    [Fact]
    public async Task GetMyProfileSummaryAsync_RedactsSensitiveContactFields()
    {
        var userId = Guid.NewGuid();
        var (uow, borrowers, _, _, _) = BuildUow();
        var borrower = MakeBorrower(userId);
        borrower.PanNumber = "ABCDE1234F";
        borrower.AadhaarLastFourDigits = "9876";
        borrower.PhoneNumber = "9999988888";
        borrower.Email = "test@example.com";

        borrowers.Setup(r => r.GetByUserIdAsync(userId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(borrower);

        var sut = new BorrowerProfilePlugin(uow.Object, AuthedUser(userId), NullLogger<BorrowerProfilePlugin>.Instance);

        var result = await sut.GetMyProfileSummaryAsync();

        result.Should().Contain("Monthly income").And.Contain("CIBIL score: 740");
        // Sensitive PII must not be exposed through the chatbot.
        result.Should().NotContain("ABCDE1234F");
        result.Should().NotContain("9876");
        result.Should().NotContain("9999988888");
        result.Should().NotContain("test@example.com");
    }

    [Fact]
    public async Task GetMyProfileSummaryAsync_NoCibilScore_SaysNotAvailable()
    {
        var userId = Guid.NewGuid();
        var (uow, borrowers, _, _, _) = BuildUow();
        var borrower = MakeBorrower(userId);
        borrower.CibilScore = null;
        borrowers.Setup(r => r.GetByUserIdAsync(userId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(borrower);

        var sut = new BorrowerProfilePlugin(uow.Object, AuthedUser(userId), NullLogger<BorrowerProfilePlugin>.Instance);

        (await sut.GetMyProfileSummaryAsync()).Should().Contain("not available");
    }

    [Fact]
    public async Task GetMyProfileSummaryAsync_ZeroIncome_DoesNotDivideByZero()
    {
        var userId = Guid.NewGuid();
        var (uow, borrowers, _, _, _) = BuildUow();
        var borrower = MakeBorrower(userId);
        borrower.MonthlyIncome = 0m;
        borrower.ExistingEmiAmount = 5_000m;
        borrowers.Setup(r => r.GetByUserIdAsync(userId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(borrower);

        var sut = new BorrowerProfilePlugin(uow.Object, AuthedUser(userId), NullLogger<BorrowerProfilePlugin>.Instance);

        var result = await sut.GetMyProfileSummaryAsync();
        result.Should().Contain("n/a");
    }

    [Fact]
    public async Task GetMyLoanApplicationsAsync_NoApplications_GuidesUser()
    {
        var userId = Guid.NewGuid();
        var borrowerId = Guid.NewGuid();
        var (uow, borrowers, _, applications, _) = BuildUow();
        borrowers.Setup(r => r.GetByUserIdAsync(userId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(MakeBorrower(userId, borrowerId));
        applications.Setup(r => r.GetByBorrowerIdAsync(
                borrowerId, It.IsAny<ApplicationStatus?>(), It.IsAny<int>(), It.IsAny<int>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((Array.Empty<LoanApplication>(), 0));

        var sut = new BorrowerProfilePlugin(uow.Object, AuthedUser(userId), NullLogger<BorrowerProfilePlugin>.Instance);

        var result = await sut.GetMyLoanApplicationsAsync();
        result.Should().Contain("don't have any loan applications");
    }

    [Fact]
    public async Task GetMyLoanApplicationsAsync_ReturnsPagedListWithEffectiveStatus()
    {
        var userId = Guid.NewGuid();
        var borrowerId = Guid.NewGuid();
        var productId = Guid.NewGuid();
        var (uow, borrowers, _, applications, _) = BuildUow();
        borrowers.Setup(r => r.GetByUserIdAsync(userId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(MakeBorrower(userId, borrowerId));

        var app = new LoanApplication
        {
            Id = Guid.NewGuid(),
            ApplicationNumber = "VC-20260418-00001",
            BorrowerId = borrowerId,
            LoanProductId = productId,
            RequestedAmount = 250_000m,
            RequestedTenureMonths = 24,
            Purpose = "Test",
            Status = ApplicationStatus.UnderReview,
            SubmittedAt = DateTime.UtcNow.AddDays(-1),
        };
        applications.Setup(r => r.GetByBorrowerIdAsync(
                borrowerId, It.IsAny<ApplicationStatus?>(), It.IsAny<int>(), It.IsAny<int>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((new[] { app }, 1));

        var sut = new BorrowerProfilePlugin(uow.Object, AuthedUser(userId), NullLogger<BorrowerProfilePlugin>.Instance);

        var result = await sut.GetMyLoanApplicationsAsync();
        result.Should().Contain("VC-20260418-00001");
        result.Should().Contain("UnderReview");
        result.Should().Contain("250,000");
    }

    [Fact]
    public async Task GetMyActiveLoansAsync_FiltersByActiveStatus()
    {
        var userId = Guid.NewGuid();
        var borrowerId = Guid.NewGuid();
        var (uow, borrowers, loans, _, _) = BuildUow();
        borrowers.Setup(r => r.GetByUserIdAsync(userId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(MakeBorrower(userId, borrowerId));

        loans.Setup(r => r.GetByBorrowerIdAsync(
                borrowerId, LoanStatus.Active, It.IsAny<int>(), It.IsAny<int>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((new[] {
                new Loan {
                    Id = Guid.NewGuid(),
                    LoanNumber = "LN-000123",
                    BorrowerId = borrowerId,
                    EmiAmount = 7500m,
                    OutstandingAmount = 150000m,
                    OverdueEmiCount = 0,
                    Status = LoanStatus.Active,
                }
            }, 1));

        var sut = new BorrowerProfilePlugin(uow.Object, AuthedUser(userId), NullLogger<BorrowerProfilePlugin>.Instance);
        var result = await sut.GetMyActiveLoansAsync();

        result.Should().Contain("LN-000123").And.Contain("7,500").And.Contain("150,000");
        loans.Verify(r => r.GetByBorrowerIdAsync(
                borrowerId, LoanStatus.Active, It.IsAny<int>(), It.IsAny<int>(), It.IsAny<CancellationToken>()),
            Times.Once,
            failMessage: "active-loans query must filter by LoanStatus.Active so closed loans never leak through");
    }

    [Fact]
    public async Task GetMyActiveLoansAsync_NoneActive_ReturnsFriendlyMessage()
    {
        var userId = Guid.NewGuid();
        var borrowerId = Guid.NewGuid();
        var (uow, borrowers, loans, _, _) = BuildUow();
        borrowers.Setup(r => r.GetByUserIdAsync(userId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(MakeBorrower(userId, borrowerId));
        loans.Setup(r => r.GetByBorrowerIdAsync(
                borrowerId, LoanStatus.Active, It.IsAny<int>(), It.IsAny<int>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((Array.Empty<Loan>(), 0));

        var sut = new BorrowerProfilePlugin(uow.Object, AuthedUser(userId), NullLogger<BorrowerProfilePlugin>.Instance);
        (await sut.GetMyActiveLoansAsync()).Should().Contain("don't have any active loans");
    }

    [Fact]
    public async Task GetMyLatestCreditScoreAsync_NoAssessment_DirectsToCreditAssessmentPage()
    {
        var userId = Guid.NewGuid();
        var borrowerId = Guid.NewGuid();
        var (uow, borrowers, _, _, assessments) = BuildUow();
        borrowers.Setup(r => r.GetByUserIdAsync(userId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(MakeBorrower(userId, borrowerId));
        assessments.Setup(r => r.GetLatestByBorrowerIdAsync(borrowerId, It.IsAny<CancellationToken>()))
            .ReturnsAsync((CreditAssessment?)null);

        var sut = new BorrowerProfilePlugin(uow.Object, AuthedUser(userId), NullLogger<BorrowerProfilePlugin>.Instance);

        var result = await sut.GetMyLatestCreditScoreAsync();
        result.Should().Contain("Get AI Credit Score");
    }

    [Fact]
    public async Task GetMyLatestCreditScoreAsync_ReturnsMostRecentScore()
    {
        var userId = Guid.NewGuid();
        var borrowerId = Guid.NewGuid();
        var (uow, borrowers, _, _, assessments) = BuildUow();
        borrowers.Setup(r => r.GetByUserIdAsync(userId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(MakeBorrower(userId, borrowerId));

        var assessment = new CreditAssessment
        {
            Id = Guid.NewGuid(),
            BorrowerId = borrowerId,
            AssessedAt = new DateTimeOffset(2026, 4, 10, 12, 0, 0, TimeSpan.Zero),
        };
        assessment.SetScoringResult(0.15m);
        assessments.Setup(r => r.GetLatestByBorrowerIdAsync(borrowerId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(assessment);

        var sut = new BorrowerProfilePlugin(uow.Object, AuthedUser(userId), NullLogger<BorrowerProfilePlugin>.Instance);

        var result = await sut.GetMyLatestCreditScoreAsync();
        result.Should().Contain("VelocityScore");
        result.Should().Contain("risk");
    }
}
