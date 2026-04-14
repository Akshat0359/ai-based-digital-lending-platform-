using FluentAssertions;
using VelocityCredit.Domain.Entities.AI;
using VelocityCredit.Domain.Enums;
using Xunit;

namespace VelocityCredit.UnitTests.Domain.Entities.AI;

[Trait("Category", "Unit")]
[Trait("Feature", "AI")]
[Trait("Entity", "FinancialHealthAssessment")]
public class FinancialHealthAssessmentTests
{
    // ── SetHealthResult ───────────────────────────────────────────────────────

    [Theory]
    [InlineData(0.05, 95, HealthCategory.Healthy)]
    [InlineData(0.09, 91, HealthCategory.Healthy)]
    [InlineData(0.10, 90, HealthCategory.AtRisk)]
    [InlineData(0.30, 70, HealthCategory.AtRisk)]
    [InlineData(0.49, 51, HealthCategory.AtRisk)]
    [InlineData(0.50, 50, HealthCategory.Critical)]
    [InlineData(0.80, 20, HealthCategory.Critical)]
    [InlineData(1.00, 0, HealthCategory.Critical)]
    public void SetHealthResult_DerivesCategoryAndScore(
        double probability, int expectedScore, HealthCategory expectedCategory)
    {
        var assessment = new FinancialHealthAssessment();
        assessment.SetHealthResult((decimal)probability);

        assessment.HealthScore.Should().Be(expectedScore);
        assessment.HealthCategory.Should().Be(expectedCategory);
        assessment.DefaultProbability.Should().Be((decimal)probability);
    }

    [Fact]
    public void SetHealthResult_WithZeroProbability_ReturnsMaxScore()
    {
        var assessment = new FinancialHealthAssessment();
        assessment.SetHealthResult(0m);

        assessment.HealthScore.Should().Be(100);
        assessment.HealthCategory.Should().Be(HealthCategory.Healthy);
    }

    [Theory]
    [InlineData(-0.01)]
    [InlineData(1.01)]
    public void SetHealthResult_WithInvalidProbability_Throws(double probability)
    {
        var assessment = new FinancialHealthAssessment();
        var act = () => assessment.SetHealthResult((decimal)probability);

        act.Should().Throw<ArgumentOutOfRangeException>();
    }

    [Fact]
    public void SetHealthResult_WithCustomThresholds_UsesCustomValues()
    {
        var assessment = new FinancialHealthAssessment();
        assessment.SetHealthResult(0.15m, healthyThreshold: 0.20m, atRiskThreshold: 0.60m);

        assessment.HealthCategory.Should().Be(HealthCategory.Healthy);
    }

    // ── DeriveHealthCategory (static) ─────────────────────────────────────────

    [Theory]
    [InlineData(0.05, HealthCategory.Healthy)]
    [InlineData(0.25, HealthCategory.AtRisk)]
    [InlineData(0.75, HealthCategory.Critical)]
    public void DeriveHealthCategory_ReturnsCorrectCategory(
        double probability, HealthCategory expected)
    {
        FinancialHealthAssessment.DeriveHealthCategory((decimal)probability)
            .Should().Be(expected);
    }

    // ── Default Values ────────────────────────────────────────────────────────

    [Fact]
    public void FinancialHealthAssessment_WhenCreated_HasSensibleDefaults()
    {
        var assessment = new FinancialHealthAssessment();

        assessment.Id.Should().NotBeEmpty();
        assessment.Recommendations.Should().Be("[]");
        assessment.TopRiskFactors.Should().Be("[]");
        assessment.ShapValues.Should().Be("{}");
        assessment.ThresholdsUsed.Should().Be("{}");
    }
}
