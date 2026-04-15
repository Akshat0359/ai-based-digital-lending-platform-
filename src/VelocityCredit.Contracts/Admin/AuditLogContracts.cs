namespace VelocityCredit.Contracts.Admin;

/// <summary>
/// Severity level for admin audit log entries.
/// </summary>
public enum AuditSeverity
{
    /// <summary>Informational action (e.g., viewing a record).</summary>
    Info,

    /// <summary>Action that warrants attention (e.g., bulk operations).</summary>
    Warning,

    /// <summary>Critical action requiring audit (e.g., role changes, deletions).</summary>
    Critical
}

/// <summary>
/// Represents an admin audit log entry capturing administrative actions performed in the system.
/// </summary>
public record AdminAuditLogDto
{
    /// <summary>Unique identifier of the audit log entry.</summary>
    public Guid Id { get; init; }

    /// <summary>Timestamp when the action was performed.</summary>
    public DateTime Timestamp { get; init; }

    /// <summary>Identifier of the admin user who performed the action.</summary>
    public string AdminUserId { get; init; } = null!;

    /// <summary>Display name of the admin user.</summary>
    public string AdminUserName { get; init; } = null!;

    /// <summary>Email address of the admin user.</summary>
    public string AdminEmail { get; init; } = null!;

    /// <summary>Description of the action performed (e.g., "ApplicationApproved").</summary>
    public string Action { get; init; } = null!;

    /// <summary>Type of entity affected (e.g., "LoanApplication", "User").</summary>
    public string EntityType { get; init; } = null!;

    /// <summary>Identifier of the affected entity, if applicable.</summary>
    public Guid? EntityId { get; init; }

    /// <summary>Severity level of the action.</summary>
    public AuditSeverity Severity { get; init; }

    /// <summary>Serialized previous value before the change, if applicable.</summary>
    public string? OldValue { get; init; }

    /// <summary>Serialized new value after the change, if applicable.</summary>
    public string? NewValue { get; init; }

    /// <summary>IP address from which the action was performed.</summary>
    public string? IpAddress { get; init; }

    /// <summary>User-Agent header from the request.</summary>
    public string? UserAgent { get; init; }

    /// <summary>Additional notes or context for the action.</summary>
    public string? Notes { get; init; }
}
