namespace VelocityCredit.Domain.Common;

/// <summary>
/// Lightweight base class for append-only audit log entities.
/// Does NOT include soft-delete, modification tracking, or RowVersion —
/// these records are immutable by design (e.g., ApplicationStatusHistory, LoanStatusHistory).
/// </summary>
public abstract class AuditLogEntity
{
    public Guid Id { get; set; } = Guid.NewGuid();

    /// <summary>UTC timestamp when this record was created.</summary>
    public DateTime CreatedAtUtc { get; set; }
}
