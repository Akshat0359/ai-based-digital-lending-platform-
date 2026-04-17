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
public class LoanProductPluginTests
{
    private static LoanProduct MakeProduct(string code = "PERSONAL") => new()
    {
        Id = Guid.NewGuid(),
        Name = "Personal Loan",
        Code = code,
        Type = LoanProductType.Personal,
        InterestRatePerAnnum = 14m,
        ProcessingFeePercent = 1m,
        MinAmount = 50_000m,
        MaxAmount = 500_000m,
        MinTenureMonths = 12,
        MaxTenureMonths = 60,
        MinCibilScore = 650,
        MinMonthlyIncome = 25_000m,
        MaxDebtToIncomeRatio = 0.50m,
        Description = "Unsecured personal loan.",
        IsActive = true,
    };


    private static (Mock<IUnitOfWork> Uow, Mock<ILoanProductRepository> Repo) MakeUow()
    {
        var repo = new Mock<ILoanProductRepository>();
        var uow = new Mock<IUnitOfWork>();
        uow.SetupGet(u => u.LoanProducts).Returns(repo.Object);
        return (uow, repo);
    }

    [Fact]
    public async Task ListLoanProductsAsync_WithProducts_ReturnsFormattedList()
    {
        var (uow, repo) = MakeUow();
        repo.Setup(r => r.GetAllActiveAsync(It.IsAny<CancellationToken>()))
            .ReturnsAsync([MakeProduct("PERSONAL"), MakeProduct("BUSINESS")]);

        var sut = new LoanProductPlugin(uow.Object, NullLogger<LoanProductPlugin>.Instance);
        var result = await sut.ListLoanProductsAsync();

        result.Should().Contain("PERSONAL");
        result.Should().Contain("BUSINESS");
        result.Should().Contain("14");
    }

    [Fact]
    public async Task ListLoanProductsAsync_Empty_ReturnsFriendlyMessage()
    {
        var (uow, repo) = MakeUow();
        repo.Setup(r => r.GetAllActiveAsync(It.IsAny<CancellationToken>()))
            .ReturnsAsync([]);
        var sut = new LoanProductPlugin(uow.Object, NullLogger<LoanProductPlugin>.Instance);
        var result = await sut.ListLoanProductsAsync();
        result.Should().Contain("No active loan products");
    }

    [Fact]
    public async Task GetLoanProductDetailsAsync_UnknownCode_ReturnsNotFound()
    {
        var (uow, repo) = MakeUow();
        repo.Setup(r => r.GetByCodeAsync("XYZ", It.IsAny<CancellationToken>()))
            .ReturnsAsync((LoanProduct?)null);
        var sut = new LoanProductPlugin(uow.Object, NullLogger<LoanProductPlugin>.Instance);
        var result = await sut.GetLoanProductDetailsAsync("XYZ");
        result.Should().Contain("No loan product");
    }

    [Fact]
    public async Task GetLoanProductDetailsAsync_Found_IncludesKeyFields()
    {
        var (uow, repo) = MakeUow();
        repo.Setup(r => r.GetByCodeAsync("PERSONAL", It.IsAny<CancellationToken>()))
            .ReturnsAsync(MakeProduct("PERSONAL"));
        var sut = new LoanProductPlugin(uow.Object, NullLogger<LoanProductPlugin>.Instance);
        var result = await sut.GetLoanProductDetailsAsync("PERSONAL");
        result.Should().Contain("Personal Loan");
        result.Should().Contain("650");
        result.Should().Contain("25,000");
    }

    [Fact]
    public async Task GetLoanProductDetailsAsync_EmptyCode_PromptsForCode()
    {
        var sut = new LoanProductPlugin(Mock.Of<IUnitOfWork>(), NullLogger<LoanProductPlugin>.Instance);
        var result = await sut.GetLoanProductDetailsAsync("");
        result.Should().Contain("product code");
    }

    [Fact]
    public async Task ListLoanProductsAsync_WhenRepositoryThrows_ReturnsFriendlyError()
    {
        var (uow, repo) = MakeUow();
        repo.Setup(r => r.GetAllActiveAsync(It.IsAny<CancellationToken>()))
            .ThrowsAsync(new InvalidOperationException("db down"));
        var sut = new LoanProductPlugin(uow.Object, NullLogger<LoanProductPlugin>.Instance);
        var result = await sut.ListLoanProductsAsync();
        result.Should().Contain("Unable");
    }
}
