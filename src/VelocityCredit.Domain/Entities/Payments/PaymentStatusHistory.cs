using VelocityCredit.Domain.Common;
using VelocityCredit.Domain.Enums;

namespace VelocityCredit.Domain.Entities.Payments;

/// <summary>
/// Immutable audit trail for every payment status transition.
/// Inherits from <see cref="AuditLogEntity"/> — NOT soft-deletable, no RowVersion.
/// Records are append-only and must never be modified or deleted.
/// </summary>
public class PaymentStatusHistory : AuditLogEntity
{
    public Guid PaymentId { get; set; }
    public PaymentStatus FromStatus { get; set; }
    public PaymentStatus ToStatus { get; set; }

    /// <summary>User ID (Guid string), "System", or "Razorpay-Webhook".</summary>
    public string ChangedBy { get; set; } = string.Empty;

    public DateTime ChangedAt { get; set; }
    public string? Notes { get; set; }

    // Navigation
    public Payment? Payment { get; set; }

    /// <summary>Factory method to create a new history entry.</summary>
    public static PaymentStatusHistory Create(
        Guid paymentId,
        PaymentStatus from,
        PaymentStatus to,
        string changedBy,
        string? notes = null) =>
        new()
        {
            PaymentId = paymentId,
            FromStatus = from,
            ToStatus = to,
            ChangedBy = changedBy,
            ChangedAt = DateTime.UtcNow,
            Notes = notes,
            CreatedAtUtc = DateTime.UtcNow,
        };
}
