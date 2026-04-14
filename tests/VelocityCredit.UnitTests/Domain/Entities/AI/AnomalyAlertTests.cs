using FluentAssertions;
using VelocityCredit.Domain.Entities.AI;
using VelocityCredit.Domain.Enums;
using Xunit;

namespace VelocityCredit.UnitTests.Domain.Entities.AI;

[Trait("Category", "Unit")]
[Trait("Feature", "AI")]
[Trait("Entity", "AnomalyAlert")]
public class AnomalyAlertTests
{
    // ── SetAnomalyScore ───────────────────────────────────────────────────────

    [Theory]
    [InlineData(-0.8f, AlertSeverity.High)]
    [InlineData(-0.51f, AlertSeverity.High)]
    [InlineData(-0.5f, AlertSeverity.Medium)]   // exactly at threshold = Medium
    [InlineData(-0.3f, AlertSeverity.Medium)]
    [InlineData(-0.01f, AlertSeverity.Medium)]
    [InlineData(0.0f, AlertSeverity.Low)]
    [InlineData(0.5f, AlertSeverity.Low)]
    public void SetAnomalyScore_DerivesSeverityCorrectly(float score, AlertSeverity expected)
    {
        var alert = new AnomalyAlert();
        alert.SetAnomalyScore(score);

        alert.AnomalyScore.Should().Be(score);
        alert.Severity.Should().Be(expected);
    }

    [Fact]
    public void SetAnomalyScore_WithCustomThreshold_UseIt()
    {
        var alert = new AnomalyAlert();
        alert.SetAnomalyScore(-0.3f, highThreshold: -0.2f);

        alert.Severity.Should().Be(AlertSeverity.High);
    }

    // ── DeriveSeverity (static) ───────────────────────────────────────────────

    [Theory]
    [InlineData(-1.0f, AlertSeverity.High)]
    [InlineData(-0.25f, AlertSeverity.Medium)]
    [InlineData(0.1f, AlertSeverity.Low)]
    public void DeriveSeverity_ReturnsCorrectValue(float score, AlertSeverity expected)
    {
        AnomalyAlert.DeriveSeverity(score).Should().Be(expected);
    }

    // ── Dismiss ───────────────────────────────────────────────────────────────

    [Fact]
    public void Dismiss_SetsStatusAndDismissalFields()
    {
        var alert = new AnomalyAlert { Status = AlertStatus.New };
        alert.Dismiss("user-123", "This is a known recurring transaction.");

        alert.Status.Should().Be(AlertStatus.Dismissed);
        alert.DismissedByUserId.Should().Be("user-123");
        alert.DismissalReason.Should().Be("This is a known recurring transaction.");
        alert.DismissedAt.Should().NotBeNull();
        alert.DismissedAt!.Value.Should().BeCloseTo(
            DateTimeOffset.UtcNow, TimeSpan.FromSeconds(5));
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public void Dismiss_WithBlankReason_Throws(string reason)
    {
        var alert = new AnomalyAlert();
        var act = () => alert.Dismiss("user-123", reason);

        act.Should().Throw<ArgumentException>();
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public void Dismiss_WithBlankUserId_Throws(string userId)
    {
        var alert = new AnomalyAlert();
        var act = () => alert.Dismiss(userId, "Valid reason text");

        act.Should().Throw<ArgumentException>();
    }

    // ── MarkViewed ────────────────────────────────────────────────────────────

    [Fact]
    public void MarkViewed_WhenNew_TransitionsToViewed()
    {
        var alert = new AnomalyAlert { Status = AlertStatus.New };
        alert.MarkViewed();

        alert.Status.Should().Be(AlertStatus.Viewed);
    }

    [Theory]
    [InlineData(AlertStatus.Viewed)]
    [InlineData(AlertStatus.Dismissed)]
    [InlineData(AlertStatus.Investigated)]
    public void MarkViewed_WhenNotNew_DoesNotChange(AlertStatus status)
    {
        var alert = new AnomalyAlert { Status = status };
        alert.MarkViewed();

        alert.Status.Should().Be(status);
    }

    // ── Default Values ────────────────────────────────────────────────────────

    [Fact]
    public void AnomalyAlert_WhenCreated_HasSensibleDefaults()
    {
        var alert = new AnomalyAlert();

        alert.Id.Should().NotBeEmpty();
        alert.Status.Should().Be(AlertStatus.New);
        alert.ShapExplanation.Should().Be("{}");
        alert.DismissedAt.Should().BeNull();
        alert.DismissedByUserId.Should().BeNull();
        alert.DismissalReason.Should().BeNull();
    }
}
