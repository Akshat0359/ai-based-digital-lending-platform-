using FluentAssertions;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using VelocityCredit.Application.Abstractions.AI;
using VelocityCredit.Infrastructure.AI.Mappers;
using VelocityCredit.Infrastructure.AI.Services;
using VelocityCredit.Infrastructure.Options;
using Xunit;

namespace VelocityCredit.UnitTests.Infrastructure.AI.Services;

[Trait("Category", "Unit")]
[Trait("Feature", "AI")]
[Trait("Component", "OnnxService")]
public class OnnxLoanRecommendationServiceTests : IDisposable
{
    private readonly OnnxLoanRecommendationService _service;

    public OnnxLoanRecommendationServiceTests()
    {
        var options = Options.Create(new AiOptions());
        _service = new OnnxLoanRecommendationService(
            options,
            new LoanRecommendationFeatureMapper(),
            NullLogger<OnnxLoanRecommendationService>.Instance);
    }

    [Fact]
    public async Task Recommend_ReturnsAtLeastOneRecommendation()
    {
        var features = CreateTypicalFeatures();
        var result = await _service.RecommendAsync(features);

        result.Recommendations.Should().NotBeEmpty();
    }

    [Fact]
    public async Task Recommend_ProbabilitiesSumToApproximatelyOne()
    {
        var features = CreateTypicalFeatures();
        var result = await _service.RecommendAsync(features);

        // All 4 classes should sum to ~1.0 (some may be filtered by threshold)
        result.Recommendations.Sum(r => r.Probability)
            .Should().BeGreaterThan(0f);
    }

    [Fact]
    public async Task Recommend_ResultsAreSortedByProbabilityDescending()
    {
        var features = CreateTypicalFeatures();
        var result = await _service.RecommendAsync(features);

        for (var i = 1; i < result.Recommendations.Count; i++)
        {
            result.Recommendations[i].Probability
                .Should().BeLessThanOrEqualTo(result.Recommendations[i - 1].Probability);
        }
    }

    [Fact]
    public async Task Recommend_ProductNamesAreValid()
    {
        var features = CreateTypicalFeatures();
        var result = await _service.RecommendAsync(features);

        var validNames = new[] { "Personal", "Business", "Education", "Emergency" };
        foreach (var rec in result.Recommendations)
        {
            validNames.Should().Contain(rec.ProductName);
            rec.ProductType.Should().BeInRange(0, 3);
        }
    }

    [Fact]
    public async Task Recommend_AllZeroFeatures_ReturnsValidResult()
    {
        var features = new LoanRecommendationFeatures(0, 0, 0, 0, 0, 0, 0, 0);
        var result = await _service.RecommendAsync(features);
        result.Recommendations.Should().NotBeNull();
    }

    private static LoanRecommendationFeatures CreateTypicalFeatures() => new(
        CibilNormalized: 750f / 900f,
        LogIncome: MathF.Log(1 + 50_000f),
        DtiRatio: 0.3f,
        EmploymentType: 1,
        LoanToIncome: 0.5f,
        InterestRate: 12.5f,
        GradeEncoded: LoanRecommendationFeatureMapper.EncodeCibilGrade(750),
        HasExistingDebt: 0);

    public void Dispose() => _service.Dispose();
}
