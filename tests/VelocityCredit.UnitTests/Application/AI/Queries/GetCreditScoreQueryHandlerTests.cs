using FluentAssertions;
using Microsoft.Extensions.Logging;
using Moq;
using VelocityCredit.Application.Abstractions;
using VelocityCredit.Application.AI.Services;
using VelocityCredit.Application.Abstractions.AI;
using VelocityCredit.Application.AI.Queries.GetCreditScore;
using VelocityCredit.Application.Abstractions.Repositories.AI;
using VelocityCredit.Application.Abstractions.Repositories.Lending;
using VelocityCredit.Domain.Entities.AI;
using VelocityCredit.Domain.Entities.Lending;
using VelocityCredit.Domain.Enums;
using VelocityCredit.Domain.ValueObjects;
using Xunit;

namespace VelocityCredit.UnitTests.Application.AI.Queries;

[Trait("Category", "Unit")]
[Trait("Feature", "AI")]
public class GetCreditScoreQueryHandlerTests
{
    [Fact]
    public async Task Handle_WhenLoanApplicationIdProvided_LinksAssessmentToApplication()
    {
        // Arrange
        var userId = Guid.NewGuid();
        var borrowerId = Guid.NewGuid();
        var productId = Guid.NewGuid();
        var applicationId = Guid.NewGuid();

        var borrowerRepo = new Mock<IBorrowerRepository>();
        borrowerRepo.Setup(x => x.GetByUserIdAsync(userId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new Borrower
            {
                Id = borrowerId,
                UserId = userId,
                MonthlyIncome = 100_000m,
                ExistingEmiAmount = 10_000m,
                CibilScore = 760,
                CibilScoreSource = BureauScoreSource.Bureau,
                CibilScoreCheckedAtUtc = DateTime.UtcNow.AddDays(-1),
                CibilScoreExpiresAtUtc = DateTime.UtcNow.AddDays(89),
                DateOfBirth = new DateOnly(1990, 1, 1),
            });

        var productRepo = new Mock<ILoanProductRepository>();
        productRepo.Setup(x => x.GetByIdAsync(productId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new LoanProduct
            {
                Id = productId,
                Name = "Personal Loan",
                Code = "PL",
                MinAmount = 50_000m,
                MaxAmount = 500_000m,
                MinTenureMonths = 6,
                MaxTenureMonths = 60,
                InterestRatePerAnnum = 12m,
                ProcessingFeePercent = 1m,
                MinAgeYears = 21,
                MaxAgeYears = 65,
                MinCibilScore = 650,
                MinMonthlyIncome = 25_000m,
            });

        var application = new LoanApplication
        {
            Id = applicationId,
            BorrowerId = borrowerId,
            LoanProductId = productId,
            RequestedAmount = 200_000m,
            RequestedTenureMonths = 24,
            Purpose = "Test",
            ApplicationNumber = "VC-20260417-00001",
        };

        var applicationRepo = new Mock<ILoanApplicationRepository>();
        applicationRepo.Setup(x => x.GetByIdAsync(applicationId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(application);
        applicationRepo.Setup(x => x.UpdateAsync(application, It.IsAny<byte[]>(), It.IsAny<CancellationToken>()))
            .Returns(Task.CompletedTask);
        applicationRepo.Setup(x => x.GetByBorrowerIdAsync(
                borrowerId, It.IsAny<ApplicationStatus?>(), It.IsAny<int>(), It.IsAny<int>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((Array.Empty<LoanApplication>(), 0));

        var loanRepo = new Mock<ILoanRepository>();
        loanRepo.Setup(x => x.GetByBorrowerIdAsync(
                borrowerId, It.IsAny<LoanStatus?>(), It.IsAny<int>(), It.IsAny<int>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((Array.Empty<Loan>(), 0));

        var assessmentRepo = new Mock<ICreditAssessmentRepository>();
        assessmentRepo.Setup(x => x.AddAsync(It.IsAny<CreditAssessment>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((CreditAssessment a, CancellationToken _) => a);

        var unitOfWork = new Mock<IUnitOfWork>();
        unitOfWork.SetupGet(x => x.Borrowers).Returns(borrowerRepo.Object);
        unitOfWork.SetupGet(x => x.LoanProducts).Returns(productRepo.Object);
        unitOfWork.SetupGet(x => x.LoanApplications).Returns(applicationRepo.Object);
        unitOfWork.SetupGet(x => x.Loans).Returns(loanRepo.Object);
        unitOfWork.SetupGet(x => x.CreditAssessments).Returns(assessmentRepo.Object);
        unitOfWork.Setup(x => x.SaveChangesAsync(It.IsAny<CancellationToken>())).ReturnsAsync(1);

        var currentUser = new Mock<ICurrentUser>();
        currentUser.SetupGet(x => x.UserId).Returns(userId.ToString());

        var scoringService = new Mock<ICreditScoringService>();
        scoringService.Setup(x => x.PredictDefaultProbabilityAsync(It.IsAny<CreditScoringFeatures>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new CreditScoreResult(0.22m, new Dictionary<string, float>()));

        var sut = new GetCreditScoreQueryHandler(
            unitOfWork.Object,
            scoringService.Object,
            new RiskFactorDeriver(),
            currentUser.Object,
            Mock.Of<ILogger<GetCreditScoreQueryHandler>>());

        var query = new GetCreditScoreQuery(
            borrowerId,
            productId,
            applicationId,
            200_000m,
            24,
            10_000m);

        // Act
        var result = await sut.Handle(query, CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeTrue();
        application.CreditAssessmentId.Should().NotBeNull();

        assessmentRepo.Verify(x => x.AddAsync(It.Is<CreditAssessment>(a => a.LoanApplicationId == applicationId), It.IsAny<CancellationToken>()), Times.Once);
        applicationRepo.Verify(x => x.UpdateAsync(application, It.IsAny<byte[]>(), It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task Handle_WhenLoanApplicationProductDiffers_ReturnsFailure()
    {
        // Arrange
        var userId = Guid.NewGuid();
        var borrowerId = Guid.NewGuid();
        var requestedProductId = Guid.NewGuid();
        var applicationProductId = Guid.NewGuid();
        var applicationId = Guid.NewGuid();

        var borrowerRepo = new Mock<IBorrowerRepository>();
        borrowerRepo.Setup(x => x.GetByUserIdAsync(userId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new Borrower
            {
                Id = borrowerId,
                UserId = userId,
                MonthlyIncome = 100_000m,
                ExistingEmiAmount = 10_000m,
                CibilScore = 760,
                CibilScoreSource = BureauScoreSource.Bureau,
                CibilScoreCheckedAtUtc = DateTime.UtcNow.AddDays(-1),
                CibilScoreExpiresAtUtc = DateTime.UtcNow.AddDays(89),
                DateOfBirth = new DateOnly(1990, 1, 1),
            });

        var productRepo = new Mock<ILoanProductRepository>();
        productRepo.Setup(x => x.GetByIdAsync(requestedProductId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new LoanProduct
            {
                Id = requestedProductId,
                Name = "Personal Loan",
                Code = "PL",
                MinAmount = 50_000m,
                MaxAmount = 500_000m,
                MinTenureMonths = 6,
                MaxTenureMonths = 60,
                InterestRatePerAnnum = 12m,
                ProcessingFeePercent = 1m,
                MinAgeYears = 21,
                MaxAgeYears = 65,
                MinCibilScore = 650,
                MinMonthlyIncome = 25_000m,
            });

        var applicationRepo = new Mock<ILoanApplicationRepository>();
        applicationRepo.Setup(x => x.GetByIdAsync(applicationId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new LoanApplication
            {
                Id = applicationId,
                BorrowerId = borrowerId,
                LoanProductId = applicationProductId,
                RequestedAmount = 200_000m,
                RequestedTenureMonths = 24,
                Purpose = "Test",
                ApplicationNumber = "VC-20260417-00002",
            });

        var assessmentRepo = new Mock<ICreditAssessmentRepository>();
        assessmentRepo.Setup(x => x.AddAsync(It.IsAny<CreditAssessment>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((CreditAssessment a, CancellationToken _) => a);

        var unitOfWork = new Mock<IUnitOfWork>();
        unitOfWork.SetupGet(x => x.Borrowers).Returns(borrowerRepo.Object);
        unitOfWork.SetupGet(x => x.LoanProducts).Returns(productRepo.Object);
        unitOfWork.SetupGet(x => x.LoanApplications).Returns(applicationRepo.Object);
        unitOfWork.SetupGet(x => x.CreditAssessments).Returns(assessmentRepo.Object);

        var currentUser = new Mock<ICurrentUser>();
        currentUser.SetupGet(x => x.UserId).Returns(userId.ToString());

        var scoringService = new Mock<ICreditScoringService>();
        scoringService.Setup(x => x.PredictDefaultProbabilityAsync(It.IsAny<CreditScoringFeatures>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new CreditScoreResult(0.22m, new Dictionary<string, float>()));

        var sut = new GetCreditScoreQueryHandler(
            unitOfWork.Object,
            scoringService.Object,
            new RiskFactorDeriver(),
            currentUser.Object,
            Mock.Of<ILogger<GetCreditScoreQueryHandler>>());

        var query = new GetCreditScoreQuery(
            borrowerId,
            requestedProductId,
            applicationId,
            200_000m,
            24,
            10_000m);

        // Act
        var result = await sut.Handle(query, CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeFalse();
        result.Error.Should().Be("The provided loan application does not match the selected loan product.");
        assessmentRepo.Verify(x => x.AddAsync(It.IsAny<CreditAssessment>(), It.IsAny<CancellationToken>()), Times.Never);
        applicationRepo.Verify(x => x.UpdateAsync(It.IsAny<LoanApplication>(), It.IsAny<byte[]>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Theory]
    [InlineData(Gender.Male, 0)]
    [InlineData(Gender.Female, 1)]
    // Gender.Other is out-of-domain for the binary-trained credit-scoring model —
    // the handler must clamp it to a trained category before scoring.
    [InlineData(Gender.Other, 0)]
    public async Task Handle_ClampsGenderToModelsTrainedDomain(Gender gender, int expectedGenderFeature)
    {
        // Arrange
        var userId = Guid.NewGuid();
        var borrowerId = Guid.NewGuid();
        var productId = Guid.NewGuid();

        var borrowerRepo = new Mock<IBorrowerRepository>();
        borrowerRepo.Setup(x => x.GetByUserIdAsync(userId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new Borrower
            {
                Id = borrowerId,
                UserId = userId,
                Gender = gender,
                MonthlyIncome = 100_000m,
                ExistingEmiAmount = 10_000m,
                CibilScore = 760,
                CibilScoreSource = BureauScoreSource.Bureau,
                CibilScoreCheckedAtUtc = DateTime.UtcNow.AddDays(-1),
                CibilScoreExpiresAtUtc = DateTime.UtcNow.AddDays(89),
                DateOfBirth = new DateOnly(1990, 1, 1),
            });

        var productRepo = new Mock<ILoanProductRepository>();
        productRepo.Setup(x => x.GetByIdAsync(productId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new LoanProduct
            {
                Id = productId,
                Name = "Personal Loan",
                Code = "PL",
                MinAmount = 50_000m,
                MaxAmount = 500_000m,
                MinTenureMonths = 6,
                MaxTenureMonths = 60,
                InterestRatePerAnnum = 12m,
                ProcessingFeePercent = 1m,
                MinAgeYears = 21,
                MaxAgeYears = 65,
                MinCibilScore = 650,
                MinMonthlyIncome = 25_000m,
            });

        var applicationRepo = new Mock<ILoanApplicationRepository>();
        applicationRepo.Setup(x => x.GetByBorrowerIdAsync(
                borrowerId, It.IsAny<ApplicationStatus?>(), It.IsAny<int>(), It.IsAny<int>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((Array.Empty<LoanApplication>(), 0));

        var loanRepo = new Mock<ILoanRepository>();
        loanRepo.Setup(x => x.GetByBorrowerIdAsync(
                borrowerId, It.IsAny<LoanStatus?>(), It.IsAny<int>(), It.IsAny<int>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((Array.Empty<Loan>(), 0));

        var assessmentRepo = new Mock<ICreditAssessmentRepository>();
        assessmentRepo.Setup(x => x.AddAsync(It.IsAny<CreditAssessment>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((CreditAssessment a, CancellationToken _) => a);

        var unitOfWork = new Mock<IUnitOfWork>();
        unitOfWork.SetupGet(x => x.Borrowers).Returns(borrowerRepo.Object);
        unitOfWork.SetupGet(x => x.LoanProducts).Returns(productRepo.Object);
        unitOfWork.SetupGet(x => x.LoanApplications).Returns(applicationRepo.Object);
        unitOfWork.SetupGet(x => x.Loans).Returns(loanRepo.Object);
        unitOfWork.SetupGet(x => x.CreditAssessments).Returns(assessmentRepo.Object);
        unitOfWork.Setup(x => x.SaveChangesAsync(It.IsAny<CancellationToken>())).ReturnsAsync(1);

        var currentUser = new Mock<ICurrentUser>();
        currentUser.SetupGet(x => x.UserId).Returns(userId.ToString());

        CreditScoringFeatures? capturedFeatures = null;
        var scoringService = new Mock<ICreditScoringService>();
        scoringService.Setup(x => x.PredictDefaultProbabilityAsync(It.IsAny<CreditScoringFeatures>(), It.IsAny<CancellationToken>()))
            .Callback<CreditScoringFeatures, CancellationToken>((f, _) => capturedFeatures = f)
            .ReturnsAsync(new CreditScoreResult(0.22m, new Dictionary<string, float>()));

        var sut = new GetCreditScoreQueryHandler(
            unitOfWork.Object,
            scoringService.Object,
            new RiskFactorDeriver(),
            currentUser.Object,
            Mock.Of<ILogger<GetCreditScoreQueryHandler>>());

        var query = new GetCreditScoreQuery(borrowerId, productId, null, 200_000m, 24, 10_000m);

        // Act
        var result = await sut.Handle(query, CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeTrue();
        capturedFeatures.Should().NotBeNull();
        capturedFeatures!.Gender.Should().Be(expectedGenderFeature,
            because: "the credit-scoring model's gender_encoded feature is binary (0/1); Other must clamp to a trained class");
        capturedFeatures.Gender.Should().BeInRange(0, 1,
            because: "out-of-domain gender values would destabilise model output");
    }

    [Fact]
    public async Task Handle_WhenCibilScoreIsExpired_FailsWithReRunInstruction()
    {
        // Arrange — a bureau score was fetched long ago and has now expired.
        var userId = Guid.NewGuid();
        var borrowerId = Guid.NewGuid();
        var productId = Guid.NewGuid();

        var borrower = new Borrower
        {
            Id = borrowerId,
            UserId = userId,
            MonthlyIncome = 100_000m,
            ExistingEmiAmount = 10_000m,
            CibilScore = 760,
            CibilScoreSource = BureauScoreSource.Bureau,
            CibilScoreCheckedAtUtc = DateTime.UtcNow.AddDays(-200),
            CibilScoreExpiresAtUtc = DateTime.UtcNow.AddDays(-110),
            DateOfBirth = new DateOnly(1990, 1, 1),
        };

        var borrowerRepo = new Mock<IBorrowerRepository>();
        borrowerRepo.Setup(x => x.GetByUserIdAsync(userId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(borrower);

        var productRepo = new Mock<ILoanProductRepository>();
        productRepo.Setup(x => x.GetByIdAsync(productId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new LoanProduct
            {
                Id = productId,
                Name = "Personal Loan",
                Code = "PL",
                MinAmount = 50_000m,
                MaxAmount = 500_000m,
                MinTenureMonths = 6,
                MaxTenureMonths = 60,
                InterestRatePerAnnum = 12m,
                ProcessingFeePercent = 1m,
                MinAgeYears = 21,
                MaxAgeYears = 65,
                MinCibilScore = 650,
                MinMonthlyIncome = 25_000m,
            });

        var unitOfWork = new Mock<IUnitOfWork>();
        unitOfWork.SetupGet(x => x.Borrowers).Returns(borrowerRepo.Object);
        unitOfWork.SetupGet(x => x.LoanProducts).Returns(productRepo.Object);

        var currentUser = new Mock<ICurrentUser>();
        currentUser.SetupGet(x => x.UserId).Returns(userId.ToString());

        var sut = new GetCreditScoreQueryHandler(
            unitOfWork.Object,
            new Mock<ICreditScoringService>().Object,
            new RiskFactorDeriver(),
            currentUser.Object,
            Mock.Of<ILogger<GetCreditScoreQueryHandler>>());

        // Act
        var result = await sut.Handle(
            new GetCreditScoreQuery(borrowerId, productId, null, 200_000m, 24, 10_000m),
            CancellationToken.None);

        // Assert — expired branch must distinguish itself from "never run".
        result.IsSuccess.Should().BeFalse();
        result.Error.Should().Contain("expired");
    }

    [Fact]
    public async Task Handle_WhenCibilScoreHasNullExpiry_TreatedAsStaleAndFails()
    {
        // Arrange — a legacy borrower has a populated CibilScore but none
        // of the new provenance fields (source / checked-at / expires-at).
        // Freshness enforcement MUST NOT be bypassed on a null expiry,
        // otherwise pre-migration rows would keep producing AI assessments
        // on unboundedly old bureau data. See review comment on
        // GetCreditScoreQueryHandler.
        var userId = Guid.NewGuid();
        var borrowerId = Guid.NewGuid();
        var productId = Guid.NewGuid();

        var borrower = new Borrower
        {
            Id = borrowerId,
            UserId = userId,
            MonthlyIncome = 100_000m,
            ExistingEmiAmount = 10_000m,
            CibilScore = 760,
            CibilScoreSource = null,
            CibilScoreCheckedAtUtc = null,
            CibilScoreExpiresAtUtc = null,
            DateOfBirth = new DateOnly(1990, 1, 1),
        };

        var borrowerRepo = new Mock<IBorrowerRepository>();
        borrowerRepo.Setup(x => x.GetByUserIdAsync(userId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(borrower);

        var productRepo = new Mock<ILoanProductRepository>();
        productRepo.Setup(x => x.GetByIdAsync(productId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new LoanProduct
            {
                Id = productId,
                Name = "Personal Loan",
                Code = "PL",
                MinAmount = 50_000m,
                MaxAmount = 500_000m,
                MinTenureMonths = 6,
                MaxTenureMonths = 60,
                InterestRatePerAnnum = 12m,
                ProcessingFeePercent = 1m,
                MinAgeYears = 21,
                MaxAgeYears = 65,
                MinCibilScore = 650,
                MinMonthlyIncome = 25_000m,
            });

        var unitOfWork = new Mock<IUnitOfWork>();
        unitOfWork.SetupGet(x => x.Borrowers).Returns(borrowerRepo.Object);
        unitOfWork.SetupGet(x => x.LoanProducts).Returns(productRepo.Object);

        var currentUser = new Mock<ICurrentUser>();
        currentUser.SetupGet(x => x.UserId).Returns(userId.ToString());

        var scoringService = new Mock<ICreditScoringService>();

        var sut = new GetCreditScoreQueryHandler(
            unitOfWork.Object,
            scoringService.Object,
            new RiskFactorDeriver(),
            currentUser.Object,
            Mock.Of<ILogger<GetCreditScoreQueryHandler>>());

        // Act
        var result = await sut.Handle(
            new GetCreditScoreQuery(borrowerId, productId, null, 200_000m, 24, 10_000m),
            CancellationToken.None);

        // Assert — stale branch: must fail and must NOT have invoked the
        // scoring model (no AI run on stale bureau data).
        result.IsSuccess.Should().BeFalse();
        result.Error.Should().Contain("re-run a bureau check");
        scoringService.Verify(
            s => s.PredictDefaultProbabilityAsync(It.IsAny<CreditScoringFeatures>(), It.IsAny<CancellationToken>()),
            Times.Never);
    }
}
