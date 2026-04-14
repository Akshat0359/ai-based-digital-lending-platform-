using FluentAssertions;
using VelocityCredit.Application.Abstractions.AI;
using VelocityCredit.Infrastructure.AI.Mappers;
using Xunit;

namespace VelocityCredit.UnitTests.Infrastructure.AI.Mappers;

[Trait("Category", "Unit")]
[Trait("Feature", "AI")]
[Trait("Component", "FeatureMapper")]
public class LoanRecommendationFeatureMapperTests
{
    private readonly LoanRecommendationFeatureMapper _mapper = new();

    [Fact]
    public void Map_ReturnsCorrectFeatureCount()
    {
        var features = CreateDefaultFeatures();
        var result = _mapper.Map(features);
        result.Should().HaveCount(LoanRecommendationFeatureMapper.FeatureCount);
    }

    [Fact]
    public void Map_PreservesFeatureOrder()
    {
        var features = new LoanRecommendationFeatures(
            CibilNormalized: 0.85f,
            LogIncome: 10.5f,
            DtiRatio: 0.3f,
            EmploymentType: 2,
            LoanToIncome: 0.5f,
            InterestRate: 14.5f,
            GradeEncoded: 5f,
            HasExistingDebt: 1);

        var result = _mapper.Map(features);
        result[0].Should().Be(0.85f);  // cibil_normalized
        result[1].Should().Be(10.5f);  // log_income
        result[2].Should().Be(0.3f);   // dti_india
        result[3].Should().Be(2f);     // employment_type
        result[4].Should().Be(0.5f);   // loan_to_income
        result[5].Should().Be(14.5f);  // int_rate_india
        result[6].Should().Be(5f);     // grade_encoded
        result[7].Should().Be(1f);     // has_existing_debt
    }

    [Theory]
    [InlineData(900, 6f)]  // A
    [InlineData(850, 6f)]  // A
    [InlineData(849, 5f)]  // B
    [InlineData(750, 5f)]  // B
    [InlineData(749, 4f)]  // C
    [InlineData(700, 4f)]  // C
    [InlineData(699, 3f)]  // D
    [InlineData(650, 3f)]  // D
    [InlineData(649, 2f)]  // E
    [InlineData(550, 2f)]  // E
    [InlineData(549, 1f)]  // F
    [InlineData(400, 1f)]  // F
    [InlineData(399, 0f)]  // G
    [InlineData(300, 0f)]  // G
    public void EncodeCibilGrade_MapsCorrectly(int cibilScore, float expected)
    {
        LoanRecommendationFeatureMapper.EncodeCibilGrade(cibilScore)
            .Should().Be(expected);
    }

    private static LoanRecommendationFeatures CreateDefaultFeatures()
    {
        return new LoanRecommendationFeatures(
            CibilNormalized: 0.8f,
            LogIncome: 10f,
            DtiRatio: 0.3f,
            EmploymentType: 1,
            LoanToIncome: 0.5f,
            InterestRate: 12f,
            GradeEncoded: 5f,
            HasExistingDebt: 0);
    }
}
