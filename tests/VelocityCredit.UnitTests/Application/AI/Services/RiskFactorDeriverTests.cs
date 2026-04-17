using FluentAssertions;
using VelocityCredit.Application.Abstractions.AI;
using VelocityCredit.Application.AI.Services;
using VelocityCredit.Domain.Entities.Lending;
using VelocityCredit.Domain.ValueObjects;
using Xunit;

namespace VelocityCredit.UnitTests.Application.AI.Services;

[Trait("Category", "Unit")]
[Trait("Feature", "AI")]
public class RiskFactorDeriverTests
{
    private static Borrower HealthyBorrower() => new()
    {
        Id = Guid.NewGuid(),
        UserId = Guid.NewGuid(),
        MonthlyIncome = 100_000m,
        ExistingEmiAmount = 0m,
        CibilScore = 780,
        DateOfBirth = new DateOnly(1990, 1, 1),
    };

    private static LoanProduct PersonalLoan() => new()
    {
        Id = Guid.NewGuid(),
        Name = "Personal Loan",
        Code = "PERSONAL",
        MinCibilScore = 650,
        MinMonthlyIncome = 25_000m,
        MaxDebtToIncomeRatio = 0.50m,
    };

    private static CreditScoringFeatures BaseFeatures(decimal income = 100_000m, decimal dti = 0.20m) =>
        new(
            MonthlyIncome: income,
            EmploymentTenureYears: 3,
            DtiRatio: dti,
            Age: 34,
            HasExistingEmi: false,
            TimesPastDue30: 0,
            TimesPastDue60: 0,
            TimesDelinquent: 0,
            ActiveTradeLines: 2,
            TotalTradeLines: 3,
            UnsecuredTradeLines: 1,
            SecuredTradeLines: 2,
            CreditProductTypeCount: 2,
            TotalEnquiries: 1,
            EducationLevel: 2,
            MaritalStatus: 1,
            Gender: 0);

    [Fact]
    public void Derive_HealthyBorrower_LowRiskProfile_ReturnsMinimalFactors()
    {
        var sut = new RiskFactorDeriver();
        var result = new CreditScoreResult(0.05m, new Dictionary<string, float>());

        var (risks, suggestions) = sut.Derive(
            HealthyBorrower(), PersonalLoan(), BaseFeatures(), result, proposedEmi: 10_000m);

        risks.Should().BeEmpty();
        suggestions.Should().BeEmpty();
    }

    [Fact]
    public void Derive_LowCibil_FlagsBelowMinimumAndSuggestsImprovement()
    {
        var borrower = HealthyBorrower();
        borrower.CibilScore = 600;
        var sut = new RiskFactorDeriver();

        var (risks, suggestions) = sut.Derive(
            borrower, PersonalLoan(), BaseFeatures(),
            new CreditScoreResult(0.10m, new Dictionary<string, float>()), 10_000m);

        risks.Should().Contain(r => r.Contains("CIBIL", StringComparison.OrdinalIgnoreCase) && r.Contains("650"));
        suggestions.Should().Contain(s => s.Contains("CIBIL", StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public void Derive_HighDti_FlagsAndRecommendsMitigation()
    {
        var sut = new RiskFactorDeriver();
        var features = BaseFeatures(dti: 0.65m); // > 0.50 cap
        var (risks, suggestions) = sut.Derive(
            HealthyBorrower(), PersonalLoan(), features,
            new CreditScoreResult(0.10m, new Dictionary<string, float>()), 10_000m);

        risks.Should().Contain(r => r.Contains("Debt-to-Income", StringComparison.OrdinalIgnoreCase));
        suggestions.Should().NotBeEmpty();
    }

    [Fact]
    public void Derive_DelinquencyHistory_IsFlagged()
    {
        var sut = new RiskFactorDeriver();
        var features = BaseFeatures() with { TimesPastDue30 = 2, TimesDelinquent = 1 };
        var (risks, _) = sut.Derive(
            HealthyBorrower(), PersonalLoan(), features,
            new CreditScoreResult(0.15m, new Dictionary<string, float>()), 10_000m);

        risks.Should().Contain(r =>
            r.Contains("past-due", StringComparison.OrdinalIgnoreCase)
            || r.Contains("delinquent", StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public void Derive_HighDefaultProbability_IsListed()
    {
        var sut = new RiskFactorDeriver();

        var (risks, _) = sut.Derive(
            HealthyBorrower(), PersonalLoan(), BaseFeatures(),
            new CreditScoreResult(0.55m, new Dictionary<string, float> { ["dti"] = 0.8f }),
            10_000m);

        risks.Should().NotBeEmpty();
        risks.Should().Contain(r => r.Contains("default probability", StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public void Derive_NoCibilScore_FlagsBureauPull()
    {
        var borrower = HealthyBorrower();
        borrower.CibilScore = null;
        var sut = new RiskFactorDeriver();

        var (risks, suggestions) = sut.Derive(
            borrower, PersonalLoan(), BaseFeatures(),
            new CreditScoreResult(0.10m, new Dictionary<string, float>()), 10_000m);

        risks.Should().Contain(r => r.Contains("CIBIL", StringComparison.OrdinalIgnoreCase));
        suggestions.Should().Contain(s => s.Contains("bureau", StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public void Derive_CapsRiskFactorsAtFive()
    {
        var sut = new RiskFactorDeriver();
        var borrower = HealthyBorrower();
        borrower.CibilScore = 500;
        borrower.MonthlyIncome = 10_000m;
        var features = BaseFeatures(income: 10_000m, dti: 0.95m) with
        {
            TimesPastDue30 = 3, TimesPastDue60 = 1, TimesDelinquent = 2,
            TotalEnquiries = 10, ActiveTradeLines = 10, TotalTradeLines = 12
        };
        var (risks, _) = sut.Derive(
            borrower, PersonalLoan(), features,
            new CreditScoreResult(0.85m, new Dictionary<string, float> { ["dti"] = 0.9f }),
            9_500m);

        risks.Count.Should().BeLessThanOrEqualTo(5);
    }
}
