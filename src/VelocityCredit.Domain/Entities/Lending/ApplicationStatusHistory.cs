using VelocityCredit.Domain.Common;
using VelocityCredit.Domain.Enums;

namespace VelocityCredit.Domain.Entities.Lending;

/// <summary>
/// Immutable audit log entry for a single application status transition.
/// Inherits from <see cref="AuditLogEntity"/> — NOT soft-deletable, no RowVersion.
/// Records are append-only and must never be modified or deleted.
/// </summary>
public class ApplicationStatusHistory : AuditLogEntity
{
    public Guid LoanApplicationId { get; set; }
    public ApplicationStatus FromStatus { get; set; }
    public ApplicationStatus ToStatus { get; set; }
    /// <summary>User ID (Guid string) or "System" for automated transitions.</summary>
    public string ChangedBy { get; set; } = string.Empty;
    public DateTime ChangedAt { get; set; }
    public string? Notes { get; set; }

    // Navigation
    public LoanApplication? LoanApplication { get; set; }

    /// <summary>Factory method to create a new history entry.</summary>
    public static ApplicationStatusHistory Create(
        Guid applicationId,
        ApplicationStatus from,
        ApplicationStatus to,
        string changedBy,
        string? notes = null) =>
        new()
        {
            LoanApplicationId = applicationId,
            FromStatus = from,
            ToStatus = to,
            ChangedBy = changedBy,
            ChangedAt = DateTime.UtcNow,
            Notes = notes,
            CreatedAtUtc = DateTime.UtcNow,
        };
}
