using VelocityCredit.Domain.Enums;

namespace VelocityCredit.Contracts.Admin;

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
    public ReconciliationStatus Status { get; init; }

    /// <summary>
    /// Admin notes explaining the reconciliation decision.
    /// </summary>
    public string Notes { get; init; } = string.Empty;
}

// ── Disbursement Request Models ──────────────────────────────────────────────

/// <summary>Request to initiate a loan disbursement transfer.</summary>
public sealed class AdminDisbursementRequest
{
    /// <summary>
    /// Full name of the beneficiary as registered with the bank.
    /// </summary>
    public string BeneficiaryName { get; init; } = string.Empty;

    /// <summary>
    /// Bank account number to credit.
    /// </summary>
    public string BeneficiaryAccountNumber { get; init; } = string.Empty;

    /// <summary>
    /// IFSC code of the beneficiary's bank branch.
    /// </summary>
    public string BeneficiaryIfsc { get; init; } = string.Empty;
}

/// <summary>Request body for retrying a failed disbursement.</summary>
public sealed class AdminRetryDisbursementRequest
{
    /// <summary>Admin-provided reason for the retry (required for audit trail).</summary>
    public string Reason { get; init; } = string.Empty;
}

/// <summary>Request body for retrying a failed notification.</summary>
public sealed class AdminRetryNotificationRequest
{
    /// <summary>Admin-provided reason for the retry (required for audit trail).</summary>
    public string Reason { get; init; } = string.Empty;
}

// ── Initialization Result ────────────────────────────────────────────────────

/// <summary>Result of system initialization.</summary>
public sealed record InitializationResultDto
{
    /// <summary>Whether roles were created during initialization.</summary>
    public bool RolesCreated { get; init; }

    /// <summary>Number of roles created.</summary>
    public int RolesCount { get; init; }

    /// <summary>Whether the super admin user was created.</summary>
    public bool UserCreated { get; init; }

    /// <summary>Identifier of the created user, if applicable.</summary>
    public Guid? UserId { get; init; }

    /// <summary>Summary message about the initialization outcome.</summary>
    public string Message { get; init; } = string.Empty;
}
