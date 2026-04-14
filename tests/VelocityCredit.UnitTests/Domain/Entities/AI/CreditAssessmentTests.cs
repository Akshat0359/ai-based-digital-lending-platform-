using FluentAssertions;
using VelocityCredit.Domain.Entities.AI;
using VelocityCredit.Domain.Enums;
using Xunit;

namespace VelocityCredit.UnitTests.Domain.Entities.AI;

[Trait("Category", "Unit")]
[Trait("Feature", "AI")]
[Trait("Entity", "CreditAssessment")]
public class CreditAssessmentTests
{
    // ── SetScoringResult ──────────────────────────────────────────────────────

    [Theory]
    [InlineData(0.05, 950, RiskLevel.Low)]
    [InlineData(0.14, 860, RiskLevel.Low)]
    [InlineData(0.15, 850, RiskLevel.Medium)]
    [InlineData(0.34, 660, RiskLevel.Medium)]
    [InlineData(0.35, 650, RiskLevel.High)]
    [InlineData(0.59, 410, RiskLevel.High)]
    [InlineData(0.60, 400, RiskLevel.VeryHigh)]
    [InlineData(0.95, 50, RiskLevel.VeryHigh)]
    public void SetScoringResult_SetsVelocityScoreAndRiskLevel(
        double probability, int expectedScore, RiskLevel expectedRisk)
    {
        var assessment = new CreditAssessment();
        assessment.SetScoringResult((decimal)probability);

        assessment.VelocityScore.Should().Be(expectedScore);
        assessment.RiskLevel.Should().Be(expectedRisk);
        assessment.DefaultProbability.Should().Be((decimal)probability);
    }

    [Fact]
    public void SetScoringResult_WithZeroProbability_ReturnsMaxScore()
    {
        var assessment = new CreditAssessment();
        assessment.SetScoringResult(0m);

        assessment.VelocityScore.Should().Be(1000);
        assessment.RiskLevel.Should().Be(RiskLevel.Low);
    }

    [Fact]
    public void SetScoringResult_WithOneProbability_ReturnsZeroScore()
    {
        var assessment = new CreditAssessment();
        assessment.SetScoringResult(1.0m);

        assessment.VelocityScore.Should().Be(0);
        assessment.RiskLevel.Should().Be(RiskLevel.VeryHigh);
    }

    [Theory]
    [InlineData(-0.01)]
    [InlineData(1.01)]
    public void SetScoringResult_WithInvalidProbability_Throws(double probability)
    {
        var assessment = new CreditAssessment();
        var act = () => assessment.SetScoringResult((decimal)probability);

        act.Should().Throw<ArgumentOutOfRangeException>();
    }

    [Fact]
    public void SetScoringResult_WithCustomThresholds_UsesCustomValues()
    {
        var assessment = new CreditAssessment();
        assessment.SetScoringResult(0.20m,
            lowThreshold: 0.10m, mediumThreshold: 0.25m, highThreshold: 0.50m);

        assessment.RiskLevel.Should().Be(RiskLevel.Medium);
    }

    // ── DeriveRiskLevel (static) ──────────────────────────────────────────────

    [Theory]
    [InlineData(0.10, RiskLevel.Low)]
    [InlineData(0.20, RiskLevel.Medium)]
    [InlineData(0.40, RiskLevel.High)]
    [InlineData(0.70, RiskLevel.VeryHigh)]
    public void DeriveRiskLevel_ReturnsCorrectLevel(double probability, RiskLevel expected)
    {
        CreditAssessment.DeriveRiskLevel((decimal)probability).Should().Be(expected);
    }

    // ── ApplyAdminOverride ────────────────────────────────────────────────────

    [Fact]
    public void ApplyAdminOverride_SetsOverrideFieldsAndClearsSystemFlag()
    {
        var assessment = new CreditAssessment();
        var adminId = Guid.NewGuid();

        assessment.ApplyAdminOverride(adminId, "Risk override approved");

        assessment.OverriddenByAdminId.Should().Be(adminId);
        assessment.OverrideReason.Should().Be("Risk override approved");
        assessment.AssessedBySystem.Should().BeFalse();
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public void ApplyAdminOverride_WithBlankReason_Throws(string reason)
    {
        var assessment = new CreditAssessment();
        var act = () => assessment.ApplyAdminOverride(Guid.NewGuid(), reason);

        act.Should().Throw<ArgumentException>();
    }

    // ── Default Values ────────────────────────────────────────────────────────

    [Fact]
    public void CreditAssessment_WhenCreated_HasSensibleDefaults()
    {
        var assessment = new CreditAssessment();

        assessment.Id.Should().NotBeEmpty();
        assessment.AssessedBySystem.Should().BeTrue();
        assessment.OverriddenByAdminId.Should().BeNull();
        assessment.OverrideReason.Should().BeNull();
        assessment.RiskFactors.Should().Be("[]");
        assessment.ImprovementSuggestions.Should().Be("[]");
        assessment.FeatureImportance.Should().Be("{}");
    }
}
