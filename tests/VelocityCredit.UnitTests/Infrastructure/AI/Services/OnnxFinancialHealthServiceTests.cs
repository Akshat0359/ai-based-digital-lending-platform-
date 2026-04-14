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
public class OnnxFinancialHealthServiceTests : IDisposable
{
    private readonly OnnxFinancialHealthService _service;

    public OnnxFinancialHealthServiceTests()
    {
        var options = Options.Create(new AiOptions());
        _service = new OnnxFinancialHealthService(
            options,
            new FinancialHealthFeatureMapper(),
            NullLogger<OnnxFinancialHealthService>.Instance);
    }

    [Fact]
    public async Task ClassifyHealth_ReturnsValidProbability()
    {
        var features = CreateHealthyProfile();
        var result = await _service.ClassifyHealthAsync(features);

        result.DelinquencyProbability.Should().BeInRange(0f, 1f);
    }

    [Fact]
    public async Task ClassifyHealth_ReturnsRecommendations()
    {
        var features = CreateHealthyProfile();
        var result = await _service.ClassifyHealthAsync(features);

        result.Recommendations.Should().NotBeEmpty();
    }

    [Fact]
    public async Task ClassifyHealth_AtRiskProfile_HigherProbability()
    {
        var healthy = CreateHealthyProfile();
        var atRisk = CreateAtRiskProfile();

        var healthyResult = await _service.ClassifyHealthAsync(healthy);
        var atRiskResult = await _service.ClassifyHealthAsync(atRisk);

        // At-risk profile should have higher delinquency probability
        atRiskResult.DelinquencyProbability
            .Should().BeGreaterThan(healthyResult.DelinquencyProbability);
    }

    [Fact]
    public async Task ClassifyHealth_HighUtilization_RecommendsReduction()
    {
        var features = CreateAtRiskProfile();
        var result = await _service.ClassifyHealthAsync(features);

        result.Recommendations.Should().Contain(r =>
            r.Contains("credit utilization", StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public async Task ClassifyHealth_AllZeroFeatures_ReturnsValidResult()
    {
        var features = new FinancialHealthFeatures(0, 0, 0, 0, 0, 0, 0, 0, 0, 0);
        var result = await _service.ClassifyHealthAsync(features);

        result.DelinquencyProbability.Should().BeInRange(0f, 1f);
        result.Recommendations.Should().NotBeNull();
    }

    private static FinancialHealthFeatures CreateHealthyProfile() => new(
        CreditUtilization: 0.2f,
        Age: 40,
        DebtToIncomeRatio: 0.15f,
        MonthlyIncome: 80_000f,
        OpenCreditLines: 5,
        RealEstateLoans: 1,
        Dependents: 1,
        PastDue30_59: 0,
        PastDue60_89: 0,
        PastDue90Plus: 0);

    private static FinancialHealthFeatures CreateAtRiskProfile() => new(
        CreditUtilization: 0.9f,
        Age: 28,
        DebtToIncomeRatio: 0.6f,
        MonthlyIncome: 20_000f,
        OpenCreditLines: 8,
        RealEstateLoans: 0,
        Dependents: 3,
        PastDue30_59: 3,
        PastDue60_89: 2,
        PastDue90Plus: 1);

    public void Dispose() => _service.Dispose();
}
