using FluentAssertions;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using VelocityCredit.Application.Abstractions;
using VelocityCredit.Application.Abstractions.Repositories.Lending;
using VelocityCredit.Domain.Entities.Lending;
using VelocityCredit.Domain.Enums;
using VelocityCredit.Infrastructure.AI.Chatbot.Plugins;
using Xunit;

namespace VelocityCredit.UnitTests.Infrastructure.AI.Chatbot.Plugins;

[Trait("Category", "Unit")]
[Trait("Feature", "AI")]
[Trait("Component", "Chatbot")]
public class EligibilityPluginTests
{
    private static IUnitOfWork WrapUow(Mock<ILoanProductRepository> productRepo, Mock<IBorrowerRepository> borrowerRepo)
    {
        var uow = new Mock<IUnitOfWork>();
        uow.SetupGet(u => u.LoanProducts).Returns(productRepo.Object);
        uow.SetupGet(u => u.Borrowers).Returns(borrowerRepo.Object);
        return uow.Object;
    }

    private static LoanProduct MakeProduct() => new()
    {
        Id = Guid.NewGuid(),
        Name = "Personal Loan",
        Code = "PERSONAL",
        Type = LoanProductType.Personal,
        InterestRatePerAnnum = 14m,
        ProcessingFeePercent = 1m,
        MinAmount = 50_000m,
        MaxAmount = 500_000m,
        MinTenureMonths = 12,
        MaxTenureMonths = 60,
        MinCibilScore = 650,
        MinMonthlyIncome = 25_000m,
        MinAgeYears = 21,
        MaxAgeYears = 60,
        IsActive = true,
    };

    private static ICurrentUser AuthedUser(Guid userId)
    {
        var cu = new Mock<ICurrentUser>();
        cu.SetupGet(x => x.IsAuthenticated).Returns(true);
        cu.SetupGet(x => x.UserId).Returns(userId.ToString());
        return cu.Object;
    }

    [Fact]
    public async Task CheckEligibilityAsync_Unauthenticated_PromptsSignIn()
    {
        var cu = new Mock<ICurrentUser>();
        cu.SetupGet(x => x.IsAuthenticated).Returns(false);

        var sut = new EligibilityPlugin(
            WrapUow(new Mock<ILoanProductRepository>(), new Mock<IBorrowerRepository>()),
            cu.Object,
            NullLogger<EligibilityPlugin>.Instance);

        var result = await sut.CheckEligibilityAsync("PERSONAL");
        result.Should().Contain("sign in", because: "Unauthenticated users must be prompted");
    }

    [Fact]
    public async Task CheckEligibilityAsync_NoCode_PromptsForCode()
    {
        var sut = new EligibilityPlugin(
            WrapUow(new Mock<ILoanProductRepository>(), new Mock<IBorrowerRepository>()),
            Mock.Of<ICurrentUser>(),
            NullLogger<EligibilityPlugin>.Instance);

        var result = await sut.CheckEligibilityAsync("");
        result.Should().Contain("interested");
    }

    [Fact]
    public async Task CheckEligibilityAsync_NoBorrower_AsksForKyc()
    {
        var userId = Guid.NewGuid();
        var productRepo = new Mock<ILoanProductRepository>();
        productRepo.Setup(r => r.GetByCodeAsync("PERSONAL", It.IsAny<CancellationToken>()))
            .ReturnsAsync(MakeProduct());
        var borrowerRepo = new Mock<IBorrowerRepository>();
        borrowerRepo.Setup(r => r.GetByUserIdAsync(userId, It.IsAny<CancellationToken>()))
            .ReturnsAsync((Borrower?)null);

        var sut = new EligibilityPlugin(
            WrapUow(productRepo, borrowerRepo),
            AuthedUser(userId),
            NullLogger<EligibilityPlugin>.Instance);

        var result = await sut.CheckEligibilityAsync("PERSONAL");
        result.Should().Contain("KYC");
    }

    [Fact]
    public async Task CheckEligibilityAsync_EligibleBorrower_ReturnsPositive()
    {
        var userId = Guid.NewGuid();
        var productRepo = new Mock<ILoanProductRepository>();
        productRepo.Setup(r => r.GetByCodeAsync("PERSONAL", It.IsAny<CancellationToken>()))
            .ReturnsAsync(MakeProduct());

        var borrower = new Borrower
        {
            Id = Guid.NewGuid(),
            UserId = userId,
            CibilScore = 750,
            MonthlyIncome = 60_000m,
            ExistingEmiAmount = 5_000m,
            DateOfBirth = new DateOnly(1990, 1, 1),
            KycStatus = KycStatus.Verified,
        };
        var borrowerRepo = new Mock<IBorrowerRepository>();
        borrowerRepo.Setup(r => r.GetByUserIdAsync(userId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(borrower);

        var sut = new EligibilityPlugin(
            WrapUow(productRepo, borrowerRepo),
            AuthedUser(userId),
            NullLogger<EligibilityPlugin>.Instance);

        var result = await sut.CheckEligibilityAsync("PERSONAL");
        result.Should().Contain("meet the baseline eligibility");
    }

    [Fact]
    public async Task CheckEligibilityAsync_IneligibleBorrower_EnumeratesReasons()
    {
        var userId = Guid.NewGuid();
        var productRepo = new Mock<ILoanProductRepository>();
        productRepo.Setup(r => r.GetByCodeAsync("PERSONAL", It.IsAny<CancellationToken>()))
            .ReturnsAsync(MakeProduct());

        var borrower = new Borrower
        {
            Id = Guid.NewGuid(),
            UserId = userId,
            CibilScore = 500, // below 650
            MonthlyIncome = 10_000m, // below 25,000
            ExistingEmiAmount = 0m,
            DateOfBirth = new DateOnly(1990, 1, 1),
            KycStatus = KycStatus.Verified,
        };
        var borrowerRepo = new Mock<IBorrowerRepository>();
        borrowerRepo.Setup(r => r.GetByUserIdAsync(userId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(borrower);

        var sut = new EligibilityPlugin(
            WrapUow(productRepo, borrowerRepo),
            AuthedUser(userId),
            NullLogger<EligibilityPlugin>.Instance);

        var result = await sut.CheckEligibilityAsync("PERSONAL");
        result.Should().Contain("do not currently meet");
    }

    [Fact]
    public async Task CheckEligibilityAsync_UnknownProduct_ReturnsNotFound()
    {
        var userId = Guid.NewGuid();
        var productRepo = new Mock<ILoanProductRepository>();
        productRepo.Setup(r => r.GetByCodeAsync(It.IsAny<string>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((LoanProduct?)null);

        var sut = new EligibilityPlugin(
            WrapUow(productRepo, new Mock<IBorrowerRepository>()),
            AuthedUser(userId),
            NullLogger<EligibilityPlugin>.Instance);

        var result = await sut.CheckEligibilityAsync("XYZ");
        result.Should().Contain("No loan product");
    }
}
