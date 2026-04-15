using VelocityCredit.Domain.Entities.Admin;
using VelocityCredit.Domain.Enums;
using FluentAssertions;
using Xunit;

namespace VelocityCredit.UnitTests.Domain.Entities.Admin;

[Trait("Category", "Unit")]
[Trait("Feature", "AdminNotifications")]
[Trait("Entity", "AdminNotificationPreference")]
public class AdminNotificationPreferenceTests
{
    // ── CreateDefault ─────────────────────────────────────────────────────────

    [Fact]
    public void CreateDefault_WithValidUserId_ReturnsDefaultPreferences()
    {
        var userId = Guid.NewGuid();
        var pref = AdminNotificationPreference.CreateDefault(userId);

        pref.AdminUserId.Should().Be(userId);
        pref.NotifyOnHighRiskApplication.Should().BeTrue();
        pref.NotifyOnReconciliationMismatch.Should().BeTrue();
        pref.NotifyOnNpaThresholdBreach.Should().BeTrue();
        pref.NotifyOnModelPerformanceDrop.Should().BeTrue();
        pref.NotifyOnDisbursementFailure.Should().BeTrue();
        pref.NotifyOnAnomalyDetected.Should().BeTrue();
        pref.NpaThresholdPercent.Should().Be(5.00m);
        pref.ModelAccuracyThresholdPercent.Should().Be(70.00m);
        pref.AlertChannel.Should().Be(AdminAlertChannel.InApp);
    }

    [Fact]
    public void CreateDefault_WithEmptyUserId_ThrowsArgumentException()
    {
        var act = () => AdminNotificationPreference.CreateDefault(Guid.Empty);
        act.Should().Throw<ArgumentException>().WithParameterName("adminUserId");
    }

    // ── Update ────────────────────────────────────────────────────────────────

    [Fact]
    public void Update_WithValidArgs_UpdatesAllFields()
    {
        var pref = AdminNotificationPreference.CreateDefault(Guid.NewGuid());

        pref.Update(
            notifyOnHighRiskApplication: false,
            notifyOnReconciliationMismatch: false,
            notifyOnNpaThresholdBreach: true,
            notifyOnModelPerformanceDrop: false,
            notifyOnDisbursementFailure: true,
            notifyOnAnomalyDetected: false,
            npaThresholdPercent: 10.00m,
            modelAccuracyThresholdPercent: 80.00m,
            alertChannel: AdminAlertChannel.Both);

        pref.NotifyOnHighRiskApplication.Should().BeFalse();
        pref.NotifyOnReconciliationMismatch.Should().BeFalse();
        pref.NotifyOnNpaThresholdBreach.Should().BeTrue();
        pref.NotifyOnModelPerformanceDrop.Should().BeFalse();
        pref.NotifyOnDisbursementFailure.Should().BeTrue();
        pref.NotifyOnAnomalyDetected.Should().BeFalse();
        pref.NpaThresholdPercent.Should().Be(10.00m);
        pref.ModelAccuracyThresholdPercent.Should().Be(80.00m);
        pref.AlertChannel.Should().Be(AdminAlertChannel.Both);
    }

    [Theory]
    [InlineData(-1)]
    [InlineData(101)]
    public void Update_WithInvalidNpaThreshold_ThrowsArgumentOutOfRange(decimal threshold)
    {
        var pref = AdminNotificationPreference.CreateDefault(Guid.NewGuid());

        var act = () => pref.Update(true, true, true, true, true, true,
            threshold, 70.00m, AdminAlertChannel.InApp);

        act.Should().Throw<ArgumentOutOfRangeException>()
            .WithParameterName("npaThresholdPercent");
    }

    [Theory]
    [InlineData(-1)]
    [InlineData(101)]
    public void Update_WithInvalidModelAccuracyThreshold_ThrowsArgumentOutOfRange(
        decimal threshold)
    {
        var pref = AdminNotificationPreference.CreateDefault(Guid.NewGuid());

        var act = () => pref.Update(true, true, true, true, true, true,
            5.00m, threshold, AdminAlertChannel.InApp);

        act.Should().Throw<ArgumentOutOfRangeException>()
            .WithParameterName("modelAccuracyThresholdPercent");
    }

    [Fact]
    public void Update_WithBoundaryValues_Succeeds()
    {
        var pref = AdminNotificationPreference.CreateDefault(Guid.NewGuid());

        pref.Update(true, true, true, true, true, true,
            0m, 100m, AdminAlertChannel.Email);

        pref.NpaThresholdPercent.Should().Be(0m);
        pref.ModelAccuracyThresholdPercent.Should().Be(100m);
        pref.AlertChannel.Should().Be(AdminAlertChannel.Email);
    }
}
