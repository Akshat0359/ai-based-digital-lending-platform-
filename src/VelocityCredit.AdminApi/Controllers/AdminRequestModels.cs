using System.ComponentModel.DataAnnotations;
using VelocityCredit.Domain.Enums;

namespace VelocityCredit.AdminApi.Controllers;

// ── Payment Request Models ───────────────────────────────────────────────────

/// <summary>Request to initiate a refund for a captured payment.</summary>
public sealed class AdminRefundRequest
{
    /// <summary>
    /// Refund amount. If null, a full refund is issued.
    /// </summary>
    public decimal? Amount { get; init; }

    /// <summary>
    /// Reason for the refund.
    /// </summary>
    [Required]
    [StringLength(500, MinimumLength = 3)]
    public string Reason { get; init; } = string.Empty;

    /// <summary>
    /// Phase 04 §27.4 — second admin who approves a high-value refund.
    /// Required (and must differ from the initiator) when the refund amount
    /// reaches <c>Razorpay:RefundDualApprovalThresholdRupees</c>. Ignored
    /// otherwise.
    /// </summary>
    public Guid? SecondaryApproverId { get; init; }
}

/// <summary>Request to manually reconcile a payment record.</summary>
public sealed class AdminReconcileRequest
{
    /// <summary>
    /// Target reconciliation status.
    /// </summary>
    [Required]
    public ReconciliationStatus Status { get; init; }

    /// <summary>
    /// Admin notes explaining the reconciliation decision.
    /// </summary>
    [Required]
    [StringLength(1000, MinimumLength = 3)]
    public string Notes { get; init; } = string.Empty;
}

// ── Disbursement Request Models ──────────────────────────────────────────────

/// <summary>Request to initiate a loan disbursement transfer.</summary>
public sealed class AdminDisbursementRequest
{
    /// <summary>
    /// Full name of the beneficiary as registered with the bank.
    /// </summary>
    [Required]
    [StringLength(200, MinimumLength = 2)]
    public string BeneficiaryName { get; init; } = string.Empty;

    /// <summary>
    /// Bank account number to credit.
    /// </summary>
    [Required]
    [StringLength(20, MinimumLength = 8)]
    public string BeneficiaryAccountNumber { get; init; } = string.Empty;

    /// <summary>
    /// IFSC code of the beneficiary's bank branch.
    /// </summary>
    [Required]
    [RegularExpression(@"^[A-Z]{4}0[A-Z0-9]{6}$", ErrorMessage = "Invalid IFSC code format.")]
    public string BeneficiaryIfsc { get; init; } = string.Empty;
}
