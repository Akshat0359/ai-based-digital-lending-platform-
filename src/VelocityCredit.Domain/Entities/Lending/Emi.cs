using VelocityCredit.Domain.Common;
using VelocityCredit.Domain.Enums;

namespace VelocityCredit.Domain.Entities.Lending;

/// <summary>
/// Represents a single EMI installment within a loan's repayment schedule.
/// Composite unique index on (LoanId, InstallmentNumber).
/// </summary>
public class Emi : BaseEntity
{
    public Guid LoanId { get; set; }
    public int InstallmentNumber { get; set; }
    public DateOnly DueDate { get; set; }

    // ── Amounts ───────────────────────────────────────────────────────────────
    public decimal TotalAmount { get; set; }
    public decimal PrincipalComponent { get; set; }
    public decimal InterestComponent { get; set; }
    /// <summary>Outstanding principal balance after this EMI is paid.</summary>
    public decimal RemainingBalance { get; set; }

    // ── Status ────────────────────────────────────────────────────────────────
    public EmiStatus Status { get; set; } = EmiStatus.Upcoming;

    // ── Payment ───────────────────────────────────────────────────────────────
    public decimal PaidAmount { get; set; }
    public DateTime? PaidAt { get; set; }
    public string? PaymentReferenceId { get; set; }

    // ── Late Fee ──────────────────────────────────────────────────────────────
    public decimal LateFee { get; set; }
    public DateTime? LateFeeCalculatedAt { get; set; }
    public DateTime? WaivedAt { get; set; }

    // ── Navigation ────────────────────────────────────────────────────────────
    public Loan? Loan { get; set; }

    // ── Domain Methods ────────────────────────────────────────────────────────

    /// <summary>Transitions Upcoming → Due (called when the due date arrives).</summary>
    public void MarkAsDue()
    {
        if (Status != EmiStatus.Upcoming)
            throw new InvalidOperationException($"Cannot mark EMI #{InstallmentNumber} as Due from status '{Status}'.");

        Status = EmiStatus.Due;
    }

    /// <summary>Transitions Due → Overdue (called when due date passes without payment).</summary>
    public void MarkAsOverdue()
    {
        if (Status != EmiStatus.Due)
            throw new InvalidOperationException($"Cannot mark EMI #{InstallmentNumber} as Overdue from status '{Status}'.");

        Status = EmiStatus.Overdue;
    }

    /// <summary>
    /// Calculates the late fee based on annual penalty rate and days overdue.
    /// Formula: LateFee = TotalAmount × (AnnualPenaltyRate / 100 / 365) × max(0, OverdueDays - GracePeriod)
    /// </summary>
    /// <param name="annualPenaltyRatePercent">Annual penalty rate (e.g., 2.0 for 2%).</param>
    /// <param name="gracePeriodDays">Grace period before late fee kicks in.</param>
    /// <returns>The calculated late fee amount in INR.</returns>
    public decimal CalculateLateFee(decimal annualPenaltyRatePercent, int gracePeriodDays)
    {
        if (Status != EmiStatus.Overdue && Status != EmiStatus.Due)
            return 0m;

        var today = DateOnly.FromDateTime(DateTime.UtcNow);
        int totalDaysLate = Math.Max(0, (today.DayNumber - DueDate.DayNumber));
        int overdueDays = Math.Max(0, totalDaysLate - gracePeriodDays);

        if (overdueDays == 0) return 0m;

        decimal dailyPenaltyRate = annualPenaltyRatePercent / 100m / 365m;
        decimal fee = MoneyConstants.Round(TotalAmount * dailyPenaltyRate * overdueDays);

        LateFee = fee;
        LateFeeCalculatedAt = DateTime.UtcNow;
        return fee;
    }

    /// <summary>Records a payment against this EMI.</summary>
    public void RecordPayment(decimal amount, string paymentReferenceId, DateTime paidAt)
    {
        if (Status == EmiStatus.Paid || Status == EmiStatus.Waived)
            throw new InvalidOperationException($"EMI #{InstallmentNumber} is already {Status}.");

        PaidAmount = MoneyConstants.Round(PaidAmount + amount);
        PaymentReferenceId = paymentReferenceId;
        PaidAt = paidAt;

        Status = PaidAmount >= TotalAmount + LateFee
            ? EmiStatus.Paid
            : EmiStatus.PartiallyPaid;
    }

    /// <summary>Waives this EMI (admin action, e.g., during foreclosure or hardship).</summary>
    public void Waive()
    {
        if (Status == EmiStatus.Paid)
            throw new InvalidOperationException($"Cannot waive EMI #{InstallmentNumber} — already Paid.");

        Status = EmiStatus.Waived;
        WaivedAt = DateTime.UtcNow;
    }
}
