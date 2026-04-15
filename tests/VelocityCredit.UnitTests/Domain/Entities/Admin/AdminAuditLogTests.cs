using VelocityCredit.Domain.Entities.Admin;
using VelocityCredit.Domain.Enums;
using FluentAssertions;
using Xunit;

namespace VelocityCredit.UnitTests.Domain.Entities.Admin;

[Trait("Category", "Unit")]
[Trait("Feature", "AdminAudit")]
[Trait("Entity", "AdminAuditLog")]
public class AdminAuditLogTests
{
    private readonly Guid _adminUserId = Guid.NewGuid();
    private readonly Guid _targetEntityId = Guid.NewGuid();
    private const string AdminUserName = "admin@velocity.com";
    private const string TargetEntityType = "LoanApplication";

    // ── Create ────────────────────────────────────────────────────────────────

    [Fact]
    public void Create_WithValidArgs_ReturnsSuccessEntry()
    {
        var correlationId = Guid.NewGuid();
        var log = AdminAuditLog.Create(
            _adminUserId, AdminUserName, AdminAction.ApplicationApproved,
            TargetEntityType, _targetEntityId,
            previousState: "{\"status\":\"UnderReview\"}",
            newState: "{\"status\":\"Approved\"}",
            reason: "Meets criteria",
            notes: "Quick review",
            ipAddress: "192.168.1.1",
            userAgent: "Mozilla/5.0",
            correlationId: correlationId);

        log.AdminUserId.Should().Be(_adminUserId);
        log.AdminUserName.Should().Be(AdminUserName);
        log.Action.Should().Be(AdminAction.ApplicationApproved);
        log.TargetEntityType.Should().Be(TargetEntityType);
        log.TargetEntityId.Should().Be(_targetEntityId);
        log.PreviousState.Should().Be("{\"status\":\"UnderReview\"}");
        log.NewState.Should().Be("{\"status\":\"Approved\"}");
        log.Reason.Should().Be("Meets criteria");
        log.Notes.Should().Be("Quick review");
        log.IpAddress.Should().Be("192.168.1.1");
        log.UserAgent.Should().Be("Mozilla/5.0");
        log.CorrelationId.Should().Be(correlationId);
        log.IsSuccess.Should().BeTrue();
        log.ErrorMessage.Should().BeNull();
        log.Id.Should().NotBeEmpty();
        log.CreatedAtUtc.Should().BeCloseTo(DateTime.UtcNow, TimeSpan.FromSeconds(5));
    }

    [Fact]
    public void Create_WithoutCorrelationId_GeneratesNewOne()
    {
        var log = AdminAuditLog.Create(
            _adminUserId, AdminUserName, AdminAction.KycVerified,
            TargetEntityType, _targetEntityId);

        log.CorrelationId.Should().NotBeEmpty();
    }

    [Fact]
    public void Create_WithEmptyAdminUserId_ThrowsArgumentException()
    {
        var act = () => AdminAuditLog.Create(
            Guid.Empty, AdminUserName, AdminAction.ApplicationApproved,
            TargetEntityType, _targetEntityId);

        act.Should().Throw<ArgumentException>().WithParameterName("adminUserId");
    }

    [Fact]
    public void Create_WithNullTargetEntityType_ThrowsArgumentException()
    {
        var act = () => AdminAuditLog.Create(
            _adminUserId, AdminUserName, AdminAction.ApplicationApproved,
            null!, _targetEntityId);

        act.Should().Throw<ArgumentException>().WithParameterName("targetEntityType");
    }

    [Fact]
    public void Create_WithEmptyTargetEntityId_ThrowsArgumentException()
    {
        var act = () => AdminAuditLog.Create(
            _adminUserId, AdminUserName, AdminAction.ApplicationApproved,
            TargetEntityType, Guid.Empty);

        act.Should().Throw<ArgumentException>().WithParameterName("targetEntityId");
    }

    // ── CreateFailure ─────────────────────────────────────────────────────────

    [Fact]
    public void CreateFailure_WithValidArgs_ReturnsFailureEntry()
    {
        var log = AdminAuditLog.CreateFailure(
            _adminUserId, AdminUserName, AdminAction.RefundInitiated,
            TargetEntityType, _targetEntityId,
            errorMessage: "Razorpay API timeout",
            ipAddress: "10.0.0.1",
            userAgent: "AdminClient/1.0");

        log.IsSuccess.Should().BeFalse();
        log.ErrorMessage.Should().Be("Razorpay API timeout");
        log.AdminUserId.Should().Be(_adminUserId);
        log.Action.Should().Be(AdminAction.RefundInitiated);
        log.CreatedAtUtc.Should().BeCloseTo(DateTime.UtcNow, TimeSpan.FromSeconds(5));
    }

    [Fact]
    public void CreateFailure_WithEmptyAdminUserId_ThrowsArgumentException()
    {
        var act = () => AdminAuditLog.CreateFailure(
            Guid.Empty, AdminUserName, AdminAction.ApplicationRejected,
            TargetEntityType, _targetEntityId, "error");

        act.Should().Throw<ArgumentException>().WithParameterName("adminUserId");
    }

    [Fact]
    public void CreateFailure_WithEmptyTargetEntityId_ThrowsArgumentException()
    {
        var act = () => AdminAuditLog.CreateFailure(
            _adminUserId, AdminUserName, AdminAction.ApplicationRejected,
            TargetEntityType, Guid.Empty, "error");

        act.Should().Throw<ArgumentException>().WithParameterName("targetEntityId");
    }

    // ── SetDuration ───────────────────────────────────────────────────────────

    [Fact]
    public void SetDuration_UpdatesDurationMs()
    {
        var log = AdminAuditLog.Create(
            _adminUserId, AdminUserName, AdminAction.ApplicationApproved,
            TargetEntityType, _targetEntityId);

        log.SetDuration(250);

        log.DurationMs.Should().Be(250);
    }
}
