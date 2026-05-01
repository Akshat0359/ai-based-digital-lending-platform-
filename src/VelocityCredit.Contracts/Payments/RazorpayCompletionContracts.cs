using VelocityCredit.Domain.Enums;

namespace VelocityCredit.Contracts.Payments;

/// <summary>
/// Refund DTO surfaced through both borrower and admin APIs.
/// Phase 03 §21.1.
/// </summary>
public sealed class RefundDto
{
    public Guid Id { get; init; }
    public Guid PaymentId { get; init; }
    public string? RazorpayRefundId { get; init; }
    public decimal Amount { get; init; }
    public string Currency { get; init; } = "INR";
    public string Reason { get; init; } = string.Empty;
    public RefundStatus Status { get; init; }
    public DateTime InitiatedAt { get; init; }
    public DateTime? ProcessedAt { get; init; }
    public string? ArnNumber { get; init; }
    public string? FailureReason { get; init; }
}

/// <summary>
/// Dispute DTO surfaced through admin APIs.
/// Phase 03 §21.1.
/// </summary>
public sealed class DisputeDto
{
    public Guid Id { get; init; }
    public Guid PaymentId { get; init; }
    public string RazorpayDisputeId { get; init; } = string.Empty;
    public decimal Amount { get; init; }
    public string Currency { get; init; } = "INR";
    public string Reason { get; init; } = string.Empty;
    public DisputeStatus Status { get; init; }
    public DateTime RaisedAt { get; init; }
    public DateTime? RespondBy { get; init; }
    public Guid? EvidenceDocumentId { get; init; }
    public DateTime? EvidenceSubmittedAt { get; init; }
    public string? Resolution { get; init; }
    public DateTime? ResolvedAt { get; init; }
}

/// <summary>
/// One row in the borrower-facing auto-debit charge history.
/// Phase 03 §21.1.
/// </summary>
public sealed class AutoDebitChargeDto
{
    public Guid PaymentId { get; init; }
    public string PaymentNumber { get; init; } = string.Empty;
    public int? InstallmentNumber { get; init; }
    public decimal Amount { get; init; }
    public PaymentStatus Status { get; init; }
    public DateTime ChargedAt { get; init; }
}

/// <summary>
/// Extended auto-debit mandate status returned to the borrower's
/// <c>AutoDebitStatus.razor</c> screen.
/// Phase 03 §21.1.
/// </summary>
public sealed class AutoDebitMandateStatusDto
{
    public Guid Id { get; init; }
    public Guid LoanId { get; init; }
    public MandateStatus Status { get; init; }
    public string? RazorpaySubscriptionId { get; init; }
    public DateTime? AuthenticatedAt { get; init; }
    public DateTime? ActivatedAt { get; init; }
    public decimal MaxAmount { get; init; }
    public string Frequency { get; init; } = "monthly";
    public string? AuthType { get; init; }
    public string? BankAccountLast4 { get; init; }
    public int TotalChargedCount { get; init; }
    public DateTime? LastChargedAt { get; init; }
    public decimal? LastChargeAmount { get; init; }
    public DateOnly? NextDebitDate { get; init; }
    public Guid? ConsentDocumentId { get; init; }
    public byte[] RowVersion { get; init; } = Array.Empty<byte>();
}

/// <summary>
/// Request body for the borrower's pause-auto-debit endpoint. Phase 03 §22.2 (B3).
/// Body is optional — clients may pause without specifying a reason.
/// </summary>
public sealed class PauseAutoDebitRequest
{
    /// <summary>Optional free-text reason persisted to the structured log.</summary>
    public string? Reason { get; init; }
}

/// <summary>
/// Consent payload submitted by the borrower when starting auto-debit setup.
/// Phase 03 §20.1 (request body for endpoint B1).
/// </summary>
public sealed class AutoDebitSetupConsentRequest
{
    /// <summary>The version string of the e-mandate consent text the borrower agreed to.</summary>
    public string ConsentVersion { get; init; } = string.Empty;

    /// <summary>True when the borrower explicitly accepted the e-mandate consent.</summary>
    public bool ConsentAccepted { get; init; }
}

/// <summary>
/// Settings snapshot of the running Razorpay integration. Read-only diagnostics
/// for the Admin "Razorpay Settings" page. Phase 03 §21.2.
/// </summary>
public sealed class RazorpaySettingsDto
{
    public RazorpayMode Mode { get; init; }

    /// <summary>Public key id with all but the last 4 chars masked, e.g. <c>rzp_live_****abcd</c>.</summary>
    public string KeyIdMasked { get; init; } = string.Empty;

    /// <summary>First 8 chars of HMAC-SHA256 of the webhook secret — never the secret itself.</summary>
    public string WebhookSecretFingerprint { get; init; } = string.Empty;

    public bool DisbursementPollingFallback { get; init; }
    public bool AutoFetchSettlements { get; init; }
    public int WebhookIpAllowListCount { get; init; }
    public string BaseUrl { get; init; } = string.Empty;
    public bool DefaultSubscriptionPlanIdConfigured { get; init; }
    public decimal DisbursementSafetyBufferRupees { get; init; }
}

/// <summary>
/// Funding-ledger row for the admin Funding Ledger page. Phase 03 §21.2.
/// </summary>
public sealed class FundingLedgerEntryDto
{
    public Guid Id { get; init; }
    public DateTime OccurredAt { get; init; }
    public FundingDirection Direction { get; init; }
    public decimal Amount { get; init; }
    public decimal SignedAmount { get; init; }
    public decimal? BalanceAfter { get; init; }
    public string Currency { get; init; } = "INR";
    public string Source { get; init; } = string.Empty;
    public string? ReferenceId { get; init; }
    public Guid? RelatedDisbursementTransferId { get; init; }
    public string? Notes { get; init; }
}

/// <summary>
/// KPI strip + projected runway for the admin Funding Ledger page.
/// Returned by the <c>GET /admin/funding-ledger/balance</c> endpoint. Phase 03 §20.2.
/// </summary>
public sealed class FundingBalanceSnapshotDto
{
    /// <summary>Latest known Razorpay merchant balance (rupees).</summary>
    public decimal CurrentBalance { get; init; }

    /// <summary>Sum of disbursements over the last 30 days (rupees).</summary>
    public decimal Disbursed30Days { get; init; }

    /// <summary>Sum of top-ups over the last 30 days (rupees).</summary>
    public decimal ToppedUp30Days { get; init; }

    /// <summary>Average daily disbursement over the last 7 days (rupees).</summary>
    public decimal SevenDayAverageDisbursement { get; init; }

    /// <summary>Projected runway in days (balance / 7-day average) — null when avg is 0.</summary>
    public int? ProjectedRunwayDays { get; init; }

    public DateTime SnapshotAt { get; init; }
}

/// <summary>
/// Request body for the admin "record top-up" endpoint. Phase 03 §20.2 (A13).
/// </summary>
public sealed class RecordFundingTopUpRequest
{
    public DateTime OccurredAt { get; init; }
    public decimal Amount { get; init; }
    public string Source { get; init; } = string.Empty;
    public string? ReferenceId { get; init; }
    public string? Notes { get; init; }
}

/// <summary>
/// Reconciliation lane returned by <c>GET /admin/reconciliation/lanes</c>.
/// Phase 03 §20.2 (A16).
/// </summary>
public sealed class ReconciliationLaneDto
{
    public string Code { get; init; } = string.Empty;
    public string DisplayName { get; init; } = string.Empty;
    public string Description { get; init; } = string.Empty;
}
