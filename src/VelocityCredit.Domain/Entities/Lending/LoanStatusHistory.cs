using VelocityCredit.Domain.Common;
using VelocityCredit.Domain.Enums;

namespace VelocityCredit.Domain.Entities.Lending;

/// <summary>
/// Immutable audit log entry for a single loan status transition.
/// Inherits from <see cref="AuditLogEntity"/> — NOT soft-deletable, no RowVersion.
/// Records are append-only and must never be modified or deleted.
/// </summary>
public class LoanStatusHistory : AuditLogEntity
{
    public Guid LoanId { get; set; }
    public LoanStatus FromStatus { get; set; }
    public LoanStatus ToStatus { get; set; }
    /// <summary>User ID (Guid string) or "System" for automated transitions.</summary>
    public string ChangedBy { get; set; } = string.Empty;
    public DateTime ChangedAt { get; set; }
    public string? Notes { get; set; }

    // Navigation
    public Loan? Loan { get; set; }

    /// <summary>Factory method to create a new history entry.</summary>
    public static LoanStatusHistory Create(
        Guid loanId,
        LoanStatus from,
        LoanStatus to,
        string changedBy,
        string? notes = null) =>
        new()
        {
            LoanId = loanId,
            FromStatus = from,
            ToStatus = to,
            ChangedBy = changedBy,
            ChangedAt = DateTime.UtcNow,
            Notes = notes,
            CreatedAtUtc = DateTime.UtcNow,
        };
}
