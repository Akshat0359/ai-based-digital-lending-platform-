using VelocityCredit.Domain.Common;
using VelocityCredit.Domain.Enums;

namespace VelocityCredit.Domain.Entities.Admin;

/// <summary>
/// Immutable, append-only record of every significant admin action.
/// Core compliance entity — every admin command that modifies data must produce an audit log entry.
/// Extends <see cref="AuditLogEntity"/> (Id + CreatedAtUtc only).
/// No soft-delete, no RowVersion, no modification tracking.
/// </summary>
public class AdminAuditLog : AuditLogEntity
{
    /// <summary>The admin who performed the action (from JWT).</summary>
    public Guid AdminUserId { get; private set; }

    /// <summary>Denormalized admin name for query performance (avoids join).</summary>
    public string AdminUserName { get; private set; } = string.Empty;

    /// <summary>The type of action performed.</summary>
    public AdminAction Action { get; private set; }

    /// <summary>Target entity type name (e.g., "LoanApplication", "Payment").</summary>
    public string TargetEntityType { get; private set; } = string.Empty;

    /// <summary>The ID of the entity being acted upon.</summary>
    public Guid TargetEntityId { get; private set; }

    /// <summary>JSON snapshot of relevant fields before the action (null for creates).</summary>
    public string? PreviousState { get; private set; }

    /// <summary>JSON snapshot of relevant fields after the action (null for deletes).</summary>
    public string? NewState { get; private set; }

    /// <summary>Admin-provided reason (required for reject, override, refund actions).</summary>
    public string? Reason { get; private set; }

    /// <summary>Additional context or admin comments.</summary>
    public string? Notes { get; private set; }

    /// <summary>IPv4 or IPv6 address of the admin.</summary>
    public string? IpAddress { get; private set; }

    /// <summary>Browser/client user agent string.</summary>
    public string? UserAgent { get; private set; }

    /// <summary>Links related audit entries (e.g., batch operations share the same CorrelationId).</summary>
    public Guid CorrelationId { get; private set; }

    /// <summary>How long the handler took (for performance auditing).</summary>
    public long? DurationMs { get; private set; }

    /// <summary>False if the handler threw an exception (audit the attempt even on failure).</summary>
    public bool IsSuccess { get; private set; } = true;

    /// <summary>Exception message if IsSuccess == false.</summary>
    public string? ErrorMessage { get; private set; }

    // Private constructor for EF Core
    private AdminAuditLog() { }

    /// <summary>Creates a successful audit log entry.</summary>
    public static AdminAuditLog Create(
        Guid adminUserId,
        string adminUserName,
        AdminAction action,
        string targetEntityType,
        Guid targetEntityId,
        string? previousState = null,
        string? newState = null,
        string? reason = null,
        string? notes = null,
        string? ipAddress = null,
        string? userAgent = null,
        Guid? correlationId = null)
    {
        if (adminUserId == Guid.Empty)
            throw new ArgumentException("Admin user ID is required.", nameof(adminUserId));
        ArgumentException.ThrowIfNullOrWhiteSpace(targetEntityType, nameof(targetEntityType));
        if (targetEntityId == Guid.Empty)
            throw new ArgumentException("Target entity ID is required.", nameof(targetEntityId));

        return new AdminAuditLog
        {
            CreatedAtUtc = DateTime.UtcNow,
            AdminUserId = adminUserId,
            AdminUserName = adminUserName ?? string.Empty,
            Action = action,
            TargetEntityType = targetEntityType,
            TargetEntityId = targetEntityId,
            PreviousState = previousState,
            NewState = newState,
            Reason = reason,
            Notes = notes,
            IpAddress = ipAddress,
            UserAgent = userAgent,
            CorrelationId = correlationId ?? Guid.NewGuid(),
            IsSuccess = true,
        };
    }

    /// <summary>Creates a failure audit log entry (handler threw an exception).</summary>
    public static AdminAuditLog CreateFailure(
        Guid adminUserId,
        string adminUserName,
        AdminAction action,
        string targetEntityType,
        Guid targetEntityId,
        string errorMessage,
        string? ipAddress = null,
        string? userAgent = null,
        Guid? correlationId = null)
    {
        if (adminUserId == Guid.Empty)
            throw new ArgumentException("Admin user ID is required.", nameof(adminUserId));
        ArgumentException.ThrowIfNullOrWhiteSpace(targetEntityType, nameof(targetEntityType));
        if (targetEntityId == Guid.Empty)
            throw new ArgumentException("Target entity ID is required.", nameof(targetEntityId));

        return new AdminAuditLog
        {
            CreatedAtUtc = DateTime.UtcNow,
            AdminUserId = adminUserId,
            AdminUserName = adminUserName ?? string.Empty,
            Action = action,
            TargetEntityType = targetEntityType,
            TargetEntityId = targetEntityId,
            IsSuccess = false,
            ErrorMessage = errorMessage,
            IpAddress = ipAddress,
            UserAgent = userAgent,
            CorrelationId = correlationId ?? Guid.NewGuid(),
        };
    }

    /// <summary>Sets the handler duration for performance auditing.</summary>
    public void SetDuration(long durationMs) => DurationMs = durationMs;
}
