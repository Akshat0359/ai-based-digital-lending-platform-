using FluentAssertions;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using VelocityCredit.Domain.ValueObjects;
using VelocityCredit.Infrastructure.AI.Mappers;
using VelocityCredit.Infrastructure.AI.Services;
using VelocityCredit.Infrastructure.Options;
using Xunit;

namespace VelocityCredit.UnitTests.Infrastructure.AI.Services;

[Trait("Category", "Unit")]
[Trait("Feature", "AI")]
[Trait("Component", "OnnxService")]
public class OnnxCreditScoringServiceTests : IDisposable
{
    private readonly OnnxCreditScoringService _service;

    public OnnxCreditScoringServiceTests()
    {
        var options = Options.Create(new AiOptions());
        _service = new OnnxCreditScoringService(
            options,
            new CreditScoringFeatureMapper(),
            NullLogger<OnnxCreditScoringService>.Instance);
    }

    [Fact]
    public async Task PredictDefaultProbability_ReturnsValidProbability()
    {
        var features = CreateTypicalBorrower();
        var result = await _service.PredictDefaultProbabilityAsync(features);

        result.DefaultProbability.Should().BeInRange(0m, 1m);
    }

    [Fact]
    public async Task PredictDefaultProbability_ReturnsFeatureImportance()
    {
        var features = CreateTypicalBorrower();
        var result = await _service.PredictDefaultProbabilityAsync(features);

        result.FeatureImportance.Should().HaveCount(14);
        result.FeatureImportance.Should().ContainKey("log_monthly_income");
        result.FeatureImportance.Should().ContainKey("estimated_dti");
    }

    [Fact]
    public async Task PredictDefaultProbability_HighRiskBorrower_HigherProbability()
    {
        var lowRisk = CreateTypicalBorrower();
        var highRisk = CreateHighRiskBorrower();

        var lowResult = await _service.PredictDefaultProbabilityAsync(lowRisk);
        var highResult = await _service.PredictDefaultProbabilityAsync(highRisk);

        // High-risk borrower should have higher default probability
        highResult.DefaultProbability.Should().BeGreaterThan(lowResult.DefaultProbability);
    }

    [Fact]
    public async Task PredictDefaultProbability_AllZeroFeatures_ReturnsValidResult()
    {
        var features = new CreditScoringFeatures(
            0m, 0, 0m, 0, false, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0);

        var result = await _service.PredictDefaultProbabilityAsync(features);
        result.DefaultProbability.Should().BeInRange(0m, 1m);
    }

    private static CreditScoringFeatures CreateTypicalBorrower() => new(
        MonthlyIncome: 50_000m,
        EmploymentTenureYears: 5,
        DtiRatio: 0.25m,
        Age: 35,
        HasExistingEmi: false,
        TimesPastDue30: 0,
        TimesPastDue60: 0,
        TimesDelinquent: 0,
        ActiveTradeLines: 5,
        TotalTradeLines: 8,
        UnsecuredTradeLines: 2,
        SecuredTradeLines: 3,
        CreditProductTypeCount: 3,
        TotalEnquiries: 2,
        EducationLevel: 2,
        MaritalStatus: 1,
        Gender: 0);

    private static CreditScoringFeatures CreateHighRiskBorrower() => new(
        MonthlyIncome: 15_000m,
        EmploymentTenureYears: 0,
        DtiRatio: 0.8m,
        Age: 22,
        HasExistingEmi: true,
        TimesPastDue30: 5,
        TimesPastDue60: 3,
        TimesDelinquent: 8,
        ActiveTradeLines: 1,
        TotalTradeLines: 2,
        UnsecuredTradeLines: 3,
        SecuredTradeLines: 0,
        CreditProductTypeCount: 1,
        TotalEnquiries: 10,
        EducationLevel: 0,
        MaritalStatus: 0,
        Gender: 1);

    public void Dispose() => _service.Dispose();
}
