using VelocityCredit.Domain.Enums;

namespace VelocityCredit.Application.Common.Interfaces;

/// <summary>
/// Marker interface for admin commands that require automatic audit logging.
/// Commands implementing this interface are intercepted by the AdminAuditBehaviour
/// pipeline, which captures before/after state snapshots and creates AdminAuditLog entries.
/// </summary>
public interface IAuditableAdminCommand
{
    /// <summary>The type of admin action being performed.</summary>
    AdminAction AuditAction { get; }

    /// <summary>The entity type being acted upon (e.g., "LoanApplication", "Payment").</summary>
    string TargetEntityType { get; }

    /// <summary>The ID of the entity being acted upon.</summary>
    Guid TargetEntityId { get; }

    /// <summary>Admin-provided reason for the action (may be null).</summary>
    string? Reason { get; }
}
