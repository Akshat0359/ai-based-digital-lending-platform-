using FluentAssertions;
using VelocityCredit.Domain.ValueObjects;
using VelocityCredit.Infrastructure.AI.Mappers;
using Xunit;

namespace VelocityCredit.UnitTests.Infrastructure.AI.Mappers;

[Trait("Category", "Unit")]
[Trait("Feature", "AI")]
[Trait("Component", "FeatureMapper")]
public class CreditScoringFeatureMapperTests
{
    private readonly CreditScoringFeatureMapper _mapper = new();

    [Fact]
    public void Map_ReturnsCorrectFeatureCount()
    {
        var features = CreateDefaultFeatures();
        var result = _mapper.Map(features);
        result.Should().HaveCount(CreditScoringFeatureMapper.FeatureCount);
    }

    [Fact]
    public void Map_CorrectlyComputesLogMonthlyIncome()
    {
        var features = CreateDefaultFeatures(monthlyIncome: 50_000m);
        var result = _mapper.Map(features);
        result[0].Should().BeApproximately(MathF.Log(1 + 50_000f), 0.001f);
    }

    [Theory]
    // Notebook uses pd.cut(bins=[0, 1, 3, 7, 15, 100]) — see Issue #3 Bug 3a.
    [InlineData(0, 0f)]   // <1 yr
    [InlineData(1, 1f)]   // 1-3 yr (1 ≤ 3)
    [InlineData(2, 1f)]   // 1-3 yr
    [InlineData(3, 1f)]   // 1-3 yr (right-inclusive cut point)
    [InlineData(4, 2f)]   // 3-7 yr
    [InlineData(7, 2f)]   // 3-7 yr (right-inclusive cut point)
    [InlineData(8, 3f)]   // 7-15 yr
    [InlineData(15, 3f)]  // 7-15 yr (right-inclusive cut point)
    [InlineData(16, 4f)]  // 15+ yr
    [InlineData(20, 4f)]  // 15+ yr
    public void Map_CorrectlyCategorizesEmploymentStability(int years, float expected)
    {
        CreditScoringFeatureMapper.CategorizeEmploymentStability(years)
            .Should().Be(expected);
    }

    [Theory]
    [InlineData(20, 0f)]  // <25
    [InlineData(25, 1f)]  // 25-35
    [InlineData(35, 2f)]  // 35-45
    [InlineData(45, 3f)]  // 45-55
    [InlineData(55, 4f)]  // 55+
    [InlineData(70, 4f)]  // 55+
    public void Map_CorrectlyCategorizesAge(int age, float expected)
    {
        CreditScoringFeatureMapper.CategorizeAge(age).Should().Be(expected);
    }

    [Fact]
    public void Map_HasExistingEmi_ReturnsOneWhenTrue()
    {
        var features = CreateDefaultFeatures(hasExistingEmi: true);
        var result = _mapper.Map(features);
        result[4].Should().Be(1f);
    }

    [Fact]
    public void Map_HasExistingEmi_ReturnsZeroWhenFalse()
    {
        var features = CreateDefaultFeatures(hasExistingEmi: false);
        var result = _mapper.Map(features);
        result[4].Should().Be(0f);
    }

    [Fact]
    public void Map_ComputesTotalDelinquencies()
    {
        var features = CreateDefaultFeatures(
            timesPastDue30: 2, timesPastDue60: 1, timesDelinquent: 3);
        var result = _mapper.Map(features);
        result[5].Should().Be(6f); // total_delinquencies
        result[6].Should().Be(1f); // has_delinquency
    }

    [Fact]
    public void Map_NoDelinquencies_HasDelinquencyIsZero()
    {
        var features = CreateDefaultFeatures(
            timesPastDue30: 0, timesPastDue60: 0, timesDelinquent: 0);
        var result = _mapper.Map(features);
        result[5].Should().Be(0f); // total_delinquencies
        result[6].Should().Be(0f); // has_delinquency
    }

    [Fact]
    public void Map_ComputesActiveRatioWithDenominatorGuard()
    {
        var features = CreateDefaultFeatures(activeTradeLines: 3, totalTradeLines: 0);
        var result = _mapper.Map(features);
        // active_ratio = 3 / (0 + 1) = 3.0
        result[7].Should().Be(3f);
    }

    [Fact]
    public void Map_ComputesUnsecuredRatioWithDenominatorGuard()
    {
        var features = CreateDefaultFeatures(
            unsecuredTradeLines: 2, securedTradeLines: 0);
        var result = _mapper.Map(features);
        // unsecured_ratio = 2 / (2 + 0 + 1) = 0.667
        result[8].Should().BeApproximately(2f / 3f, 0.001f);
    }

    [Fact]
    public void Map_ZeroIncome_ProducesValidOutput()
    {
        var features = CreateDefaultFeatures(monthlyIncome: 0m);
        var result = _mapper.Map(features);
        result[0].Should().BeApproximately(MathF.Log(1f), 0.001f); // log(1) = 0
    }

    [Fact]
    public void Map_IncludesDemographicEncodings()
    {
        var features = CreateDefaultFeatures(
            educationLevel: 3, maritalStatus: 1, gender: 0);
        var result = _mapper.Map(features);
        result[11].Should().Be(3f); // education_encoded
        result[12].Should().Be(1f); // marital_encoded
        result[13].Should().Be(0f); // gender_encoded
    }

    private static CreditScoringFeatures CreateDefaultFeatures(
        decimal monthlyIncome = 30_000m,
        int employmentTenureYears = 5,
        decimal dtiRatio = 0.3m,
        int age = 30,
        bool hasExistingEmi = false,
        int timesPastDue30 = 0,
        int timesPastDue60 = 0,
        int timesDelinquent = 0,
        int activeTradeLines = 5,
        int totalTradeLines = 10,
        int unsecuredTradeLines = 2,
        int securedTradeLines = 3,
        int creditProductTypeCount = 3,
        int totalEnquiries = 2,
        int educationLevel = 2,
        int maritalStatus = 1,
        int gender = 0)
    {
        return new CreditScoringFeatures(
            monthlyIncome, employmentTenureYears, dtiRatio, age, hasExistingEmi,
            timesPastDue30, timesPastDue60, timesDelinquent,
            activeTradeLines, totalTradeLines, unsecuredTradeLines, securedTradeLines,
            creditProductTypeCount, totalEnquiries,
            educationLevel, maritalStatus, gender);
    }
}
