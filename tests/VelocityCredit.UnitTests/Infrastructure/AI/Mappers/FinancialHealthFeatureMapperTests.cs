using FluentAssertions;
using VelocityCredit.Domain.ValueObjects;
using VelocityCredit.Infrastructure.AI.Mappers;
using Xunit;

namespace VelocityCredit.UnitTests.Infrastructure.AI.Mappers;

[Trait("Category", "Unit")]
[Trait("Feature", "AI")]
[Trait("Component", "FeatureMapper")]
public class FinancialHealthFeatureMapperTests
{
    private readonly FinancialHealthFeatureMapper _mapper = new();

    [Fact]
    public void Map_ReturnsCorrectFeatureCount()
    {
        var features = CreateDefaultFeatures();
        var result = _mapper.Map(features);
        result.Should().HaveCount(FinancialHealthFeatureMapper.FeatureCount);
    }

    [Fact]
    public void Map_ClipsCreditUtilization()
    {
        var features = CreateDefaultFeatures(creditUtilization: 2.5f);
        var result = _mapper.Map(features);
        result[0].Should().Be(1.5f); // Clipped to max 1.5
    }

    [Fact]
    public void Map_ClipsDebtToIncomeRatio()
    {
        var features = CreateDefaultFeatures(debtToIncomeRatio: 5.0f);
        var result = _mapper.Map(features);
        result[2].Should().Be(3.0f); // Clipped to max 3.0
    }

    [Theory]
    [InlineData(25, 20)]
    [InlineData(30, 20)]
    [InlineData(15, 15)]
    [InlineData(0, 0)]
    public void Map_ClipsPastDueCounts(int input, int expected)
    {
        var features = CreateDefaultFeatures(pastDue30_59: input);
        var result = _mapper.Map(features);
        result[7].Should().Be(expected);
    }

    [Fact]
    public void Map_ComputesMonthlyIncomeLog()
    {
        var features = CreateDefaultFeatures(monthlyIncome: 50_000f);
        var result = _mapper.Map(features);
        result[10].Should().BeApproximately(MathF.Log(1 + 50_000f), 0.001f);
    }

    [Fact]
    public void Map_ComputesTotalPastDue()
    {
        var features = CreateDefaultFeatures(
            pastDue30_59: 2, pastDue60_89: 1, pastDue90Plus: 3);
        var result = _mapper.Map(features);
        result[11].Should().Be(6f); // total_past_due
        result[12].Should().Be(1f); // has_past_due
    }

    [Fact]
    public void Map_NoPastDue_HasPastDueIsZero()
    {
        var features = CreateDefaultFeatures(
            pastDue30_59: 0, pastDue60_89: 0, pastDue90Plus: 0);
        var result = _mapper.Map(features);
        result[11].Should().Be(0f); // total_past_due
        result[12].Should().Be(0f); // has_past_due
    }

    [Fact]
    public void Map_NegativeIncome_ClampedToZero()
    {
        var features = CreateDefaultFeatures(monthlyIncome: -1000f);
        var result = _mapper.Map(features);
        result[3].Should().Be(0f); // monthly_income clamped
        result[10].Should().BeApproximately(MathF.Log(1f), 0.001f); // log(1) = 0
    }

    [Fact]
    public void Map_NegativeCreditUtilization_ClampedToZero()
    {
        var features = CreateDefaultFeatures(creditUtilization: -0.5f);
        var result = _mapper.Map(features);
        result[0].Should().Be(0f);
    }

    [Fact]
    public void Map_PreservesRawFieldsInCorrectOrder()
    {
        var features = CreateDefaultFeatures(
            age: 45, openCreditLines: 3, realEstateLoans: 1, dependents: 2);
        var result = _mapper.Map(features);
        result[1].Should().Be(45f);  // age
        result[4].Should().Be(3f);   // open_credit_lines
        result[5].Should().Be(1f);   // real_estate_loans
        result[6].Should().Be(2f);   // dependents
    }

    private static FinancialHealthFeatures CreateDefaultFeatures(
        float creditUtilization = 0.5f,
        int age = 35,
        float debtToIncomeRatio = 0.3f,
        float monthlyIncome = 30_000f,
        int openCreditLines = 5,
        int realEstateLoans = 0,
        int dependents = 1,
        int pastDue30_59 = 0,
        int pastDue60_89 = 0,
        int pastDue90Plus = 0)
    {
        return new FinancialHealthFeatures(
            creditUtilization, age, debtToIncomeRatio, monthlyIncome,
            openCreditLines, realEstateLoans, dependents,
            pastDue30_59, pastDue60_89, pastDue90Plus);
    }
}
