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
    /// <summary>
    /// Builds a stub <see cref="ICreditScoringOptionsView"/> exposing a fixed
    /// CIBIL blend weight. Used by every handler test so the production
    /// post-hoc CIBIL blend (Issue #3) is exercised exactly as it runs in
    /// production but with a deterministic weight.
    /// </summary>
    private static ICreditScoringOptionsView CreateBlendWeightView(decimal weight)
    {
        var view = new Mock<ICreditScoringOptionsView>();
        view.SetupGet(x => x.Snapshot)
            .Returns(new CreditScoringOptionsSnapshot(CibilBlendWeight: weight));
        return view.Object;
    }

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
            CreateBlendWeightView(0.5m),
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
            CreateBlendWeightView(0.5m),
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
            CreateBlendWeightView(0.5m),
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
            CreateBlendWeightView(0.5m),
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
            CreateBlendWeightView(0.5m),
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

    // ── Issue #3: notebook-aligned DTI + CIBIL post-hoc blend ──────────────

    /// <summary>
    /// Verifies the post-hoc CIBIL blend (Issue #3) drags a model-only "all
    /// looks fine" probability up for a low-CIBIL borrower so the resulting
    /// VelocityScore lands in the High/VeryHigh band — the regression that
    /// caused Account B to get 954/1000 in the testing doc.
    /// </summary>
    [Theory]
    // Low CIBIL ⇒ blended P(default) should be high regardless of model_p.
    // (1-0.5)*0.10 + 0.5*((900-394)/600) = 0.05 + 0.4217 = 0.4717 ⇒ score ≈ 528
    [InlineData(394, 0.10, 0.4717)]
    // High CIBIL ⇒ blended P(default) stays low.
    // (1-0.5)*0.10 + 0.5*((900-886)/600) = 0.05 + 0.0117 = 0.0617 ⇒ score ≈ 938
    [InlineData(886, 0.10, 0.0617)]
    // Mid CIBIL midweight pulls toward 0.5.
    [InlineData(600, 0.20, 0.35)]
    public async Task Handle_BlendsModelProbabilityWithCibilPrior(
        int cibil, double modelP, double expectedBlendedP)
    {
        // Arrange
        var (sut, _, capturedAssessmentRef, _) = BuildHandlerForBlendTest(
            cibil, (decimal)modelP, blendWeight: 0.5m);

        // Act
        var result = await sut.Handle(
            new GetCreditScoreQuery(
                capturedAssessmentRef.BorrowerId,
                capturedAssessmentRef.ProductId,
                null, 200_000m, 24, 10_000m),
            CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeTrue();
        capturedAssessmentRef.Captured.Should().NotBeNull();
        capturedAssessmentRef.Captured!.DefaultProbability.Should().BeApproximately(
            (decimal)expectedBlendedP, 0.001m,
            because: "the handler should blend the model output with the CIBIL prior using the configured weight");
    }

    /// <summary>
    /// With <c>CibilBlendWeight = 0.0</c> the blended probability collapses
    /// to the model output — useful as an AB-test toggle and also as a
    /// regression guard that the CIBIL prior is not silently always applied.
    /// </summary>
    [Fact]
    public async Task Handle_WhenBlendWeightIsZero_UsesPureModelProbability()
    {
        var (sut, _, capturedAssessmentRef, _) = BuildHandlerForBlendTest(
            cibilScore: 350, modelDefaultProbability: 0.12m, blendWeight: 0.0m);

        var result = await sut.Handle(
            new GetCreditScoreQuery(
                capturedAssessmentRef.BorrowerId,
                capturedAssessmentRef.ProductId,
                null, 200_000m, 24, 10_000m),
            CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        capturedAssessmentRef.Captured!.DefaultProbability.Should().Be(0.12m);
    }

    /// <summary>
    /// With <c>CibilBlendWeight = 1.0</c> the blended probability is the
    /// pure CIBIL prior — the model output is ignored. Verifies the upper
    /// bound of the blend so misconfigurations are bounded.
    /// </summary>
    [Fact]
    public async Task Handle_WhenBlendWeightIsOne_UsesPureCibilPrior()
    {
        var (sut, _, capturedAssessmentRef, _) = BuildHandlerForBlendTest(
            cibilScore: 750, modelDefaultProbability: 0.99m, blendWeight: 1.0m);

        var result = await sut.Handle(
            new GetCreditScoreQuery(
                capturedAssessmentRef.BorrowerId,
                capturedAssessmentRef.ProductId,
                null, 200_000m, 24, 10_000m),
            CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        // (900 - 750) / 600 = 0.25
        capturedAssessmentRef.Captured!.DefaultProbability.Should().BeApproximately(0.25m, 0.001m);
    }

    /// <summary>
    /// Pure unit coverage of the blend formula at the boundaries — these
    /// are the values the testing doc and the manual UI checks rely on.
    /// </summary>
    [Theory]
    [InlineData(900, 0.0, 0.5, 0.0)]    // Bureau ceiling ⇒ prior 0
    [InlineData(300, 0.0, 0.5, 0.5)]    // Bureau floor ⇒ prior 1
    [InlineData(150, 0.0, 0.5, 0.5)]    // Out-of-range CIBIL clamps to floor
    [InlineData(950, 0.0, 0.5, 0.0)]    // Out-of-range CIBIL clamps to ceiling
    [InlineData(600, 0.4, 0.5, 0.45)]   // (1-0.5)*0.4 + 0.5*0.5 = 0.45
    [InlineData(600, 0.4, -1.0, 0.4)]   // Out-of-range weight clamps to 0
    [InlineData(600, 0.4, 2.0, 0.5)]    // Out-of-range weight clamps to 1 (pure CIBIL prior)
    public void BlendModelWithCibilPrior_ProducesExpectedValueAtBoundaries(
        int cibil, double modelP, double weight, double expected)
    {
        var actual = GetCreditScoreQueryHandler.BlendModelWithCibilPrior(
            (decimal)modelP, cibil, (decimal)weight);

        actual.Should().BeApproximately((decimal)expected, 0.001m);
    }

    /// <summary>
    /// Helper for the CIBIL-blend tests — builds a handler whose
    /// <c>ICreditScoringService</c> always returns a fixed model probability
    /// and whose <c>ICreditScoringOptionsView</c> always returns the
    /// supplied weight, so every test only varies the inputs of interest.
    /// </summary>
    private static (
        GetCreditScoreQueryHandler Sut,
        Mock<ICreditScoringService> ScoringService,
        BlendTestRefs Refs,
        Mock<IUnitOfWork> UnitOfWork) BuildHandlerForBlendTest(
        int cibilScore,
        decimal modelDefaultProbability,
        decimal blendWeight)
    {
        var userId = Guid.NewGuid();
        var borrowerId = Guid.NewGuid();
        var productId = Guid.NewGuid();

        var borrowerRepo = new Mock<IBorrowerRepository>();
        borrowerRepo.Setup(x => x.GetByUserIdAsync(userId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new Borrower
            {
                Id = borrowerId,
                UserId = userId,
                MonthlyIncome = 100_000m,
                ExistingEmiAmount = 10_000m,
                CibilScore = cibilScore,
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
                MinCibilScore = 300,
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

        var refs = new BlendTestRefs { BorrowerId = borrowerId, ProductId = productId };
        var assessmentRepo = new Mock<ICreditAssessmentRepository>();
        assessmentRepo.Setup(x => x.AddAsync(It.IsAny<CreditAssessment>(), It.IsAny<CancellationToken>()))
            .Callback<CreditAssessment, CancellationToken>((a, _) => refs.Captured = a)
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
            .ReturnsAsync(new CreditScoreResult(modelDefaultProbability, new Dictionary<string, float>()));

        var sut = new GetCreditScoreQueryHandler(
            unitOfWork.Object,
            scoringService.Object,
            new RiskFactorDeriver(),
            CreateBlendWeightView(blendWeight),
            currentUser.Object,
            Mock.Of<ILogger<GetCreditScoreQueryHandler>>());

        return (sut, scoringService, refs, unitOfWork);
    }

    private sealed class BlendTestRefs
    {
        public Guid BorrowerId { get; set; }
        public Guid ProductId { get; set; }
        public CreditAssessment? Captured { get; set; }
    }
}
