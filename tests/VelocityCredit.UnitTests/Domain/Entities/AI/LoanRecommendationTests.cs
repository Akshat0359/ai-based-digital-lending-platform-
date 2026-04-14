using FluentAssertions;
using VelocityCredit.Domain.Entities.AI;
using Xunit;

namespace VelocityCredit.UnitTests.Domain.Entities.AI;

[Trait("Category", "Unit")]
[Trait("Feature", "AI")]
[Trait("Entity", "LoanRecommendation")]
public class LoanRecommendationTests
{
    // ── IsValid ───────────────────────────────────────────────────────────────

    [Fact]
    public void IsValid_WhenNotExpired_ReturnsTrue()
    {
        var recommendation = LoanRecommendation.Create(
            Guid.NewGuid(), "[]", "v1", "Model", expiryHours: 24);

        recommendation.IsValid().Should().BeTrue();
    }

    [Fact]
    public void IsValid_WhenExpired_ReturnsFalse()
    {
        var recommendation = new LoanRecommendation
        {
            ExpiresAt = DateTimeOffset.UtcNow.AddHours(-1)
        };

        recommendation.IsValid().Should().BeFalse();
    }

    // ── IsValidAt ─────────────────────────────────────────────────────────────

    [Fact]
    public void IsValidAt_BeforeExpiry_ReturnsTrue()
    {
        var recommendation = LoanRecommendation.Create(
            Guid.NewGuid(), "[]", "v1", "Model", expiryHours: 24);

        recommendation.IsValidAt(DateTimeOffset.UtcNow).Should().BeTrue();
    }

    [Fact]
    public void IsValidAt_AfterExpiry_ReturnsFalse()
    {
        var recommendation = LoanRecommendation.Create(
            Guid.NewGuid(), "[]", "v1", "Model", expiryHours: 24);

        recommendation.IsValidAt(DateTimeOffset.UtcNow.AddHours(25)).Should().BeFalse();
    }

    // ── Create ────────────────────────────────────────────────────────────────

    [Fact]
    public void Create_SetsFieldsCorrectly()
    {
        var borrowerId = Guid.NewGuid();
        var recommendation = LoanRecommendation.Create(
            borrowerId, "[{\"ProductCode\":\"PERSONAL\"}]", "v1", "LightGBM", 48);

        recommendation.BorrowerId.Should().Be(borrowerId);
        recommendation.Recommendations.Should().Contain("PERSONAL");
        recommendation.ModelVersion.Should().Be("v1");
        recommendation.ModelName.Should().Be("LightGBM");
        recommendation.GeneratedAt.Should().BeCloseTo(
            DateTimeOffset.UtcNow, TimeSpan.FromSeconds(5));
        recommendation.ExpiresAt.Should().BeCloseTo(
            DateTimeOffset.UtcNow.AddHours(48), TimeSpan.FromSeconds(5));
    }

    [Fact]
    public void Create_DefaultExpiry_Is24Hours()
    {
        var recommendation = LoanRecommendation.Create(
            Guid.NewGuid(), "[]", "v1", "Model");

        var diff = recommendation.ExpiresAt - recommendation.GeneratedAt;
        diff.TotalHours.Should().BeApproximately(24, 0.01);
    }

    // ── Default Values ────────────────────────────────────────────────────────

    [Fact]
    public void LoanRecommendation_WhenCreated_HasSensibleDefaults()
    {
        var recommendation = new LoanRecommendation();

        recommendation.Id.Should().NotBeEmpty();
        recommendation.Recommendations.Should().Be("[]");
        recommendation.ModelVersion.Should().BeEmpty();
    }
}
