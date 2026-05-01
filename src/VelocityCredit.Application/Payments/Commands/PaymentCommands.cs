using MediatR;
using VelocityCredit.Application.Common;
using VelocityCredit.Application.Common.Behaviors;
using VelocityCredit.Contracts.Payments;

namespace VelocityCredit.Application.Payments.Commands;

/// <summary>Creates a Razorpay order for an EMI payment.</summary>
public record CreatePaymentOrderCommand(
    Guid LoanId,
    Guid EmiId,
    decimal Amount
) : IRequest<Result<PaymentOrderDto>>, IIdempotentCommand
{
    public string IdempotencyKey => $"vc-emi-{LoanId}-{EmiId}";
}

/// <summary>Verifies a Razorpay payment signature after client-side checkout.</summary>
public record VerifyPaymentCommand(
    string RazorpayOrderId,
    string RazorpayPaymentId,
    string RazorpaySignature
) : IRequest<Result<PaymentVerificationDto>>;

/// <summary>Processes an inbound Razorpay webhook event.</summary>
/// <param name="RawBody">Verbatim request body — required for HMAC verification.</param>
/// <param name="SignatureHeader">Value of the <c>X-Razorpay-Signature</c> request header.</param>
/// <param name="SourceIp">
/// Optional remote-IP. When <see cref="VelocityCredit.Domain.Enums.RazorpayMode.Live"/>
/// is in effect the dispatcher checks this against
/// <c>RazorpayOptions.WebhookIpAllowList</c>. Sandbox/Mock ignore the field.
/// </param>
public record ProcessWebhookCommand(
    string RawBody,
    string SignatureHeader,
    string? SourceIp = null
) : IRequest<Result>;

/// <summary>Initiates a disbursement transfer to the borrower's bank account.</summary>
public record InitiateDisbursementCommand(
    Guid LoanId,
    string BeneficiaryName,
    string BeneficiaryAccountNumber,
    string BeneficiaryIfsc
) : IRequest<Result<DisbursementTransferDto>>, ITransactionalCommand;

/// <summary>Sets up an e-NACH auto-debit mandate for a loan.</summary>
public record SetupAutoDebitCommand(
    Guid LoanId
) : IRequest<Result<AutoDebitSetupDto>>;

/// <summary>Cancels an active auto-debit mandate.</summary>
public record CancelAutoDebitCommand(
    Guid MandateId,
    string? Reason = null
) : IRequest<Result>;

/// <summary>
/// Pauses an active auto-debit mandate at Razorpay (and locally) — borrower-initiated.
/// Phase 02 §11.8.
/// </summary>
public record PauseAutoDebitCommand(
    Guid MandateId,
    string? Reason = null
) : IRequest<Result>;

/// <summary>
/// Resumes a paused auto-debit mandate at Razorpay (and locally) — borrower-initiated.
/// Phase 02 §11.8.
/// </summary>
public record ResumeAutoDebitCommand(
    Guid MandateId
) : IRequest<Result>;

/// <summary>Initiates a refund for a captured payment.</summary>
/// <param name="PaymentId">Captured payment to refund.</param>
/// <param name="Amount">Refund amount in rupees, or <c>null</c> for a full refund.</param>
/// <param name="Reason">Free-text reason captured from the admin (audited).</param>
/// <param name="SecondaryApproverId">
/// Phase 04 §27.4 — distinct admin user who approves a high-value refund. Required
/// (and must differ from the initiating admin) when <paramref name="Amount"/> exceeds
/// <c>Razorpay:RefundDualApprovalThresholdRupees</c>. Ignored otherwise.
/// </param>
public record InitiateRefundCommand(
    Guid PaymentId,
    decimal? Amount,
    string Reason,
    Guid? SecondaryApproverId = null
) : IRequest<Result<PaymentDetailDto>>, ITransactionalCommand;

/// <summary>Completes a foreclosure payment after Razorpay checkout.</summary>
public record CompleteForeclosurePaymentCommand(
    Guid LoanId,
    string RazorpayPaymentId,
    string RazorpaySignature
) : IRequest<Result<PaymentDetailDto>>, ITransactionalCommand;

/// <summary>Creates a Razorpay order for loan foreclosure (no EMI ID required).</summary>
public record CreateForeclosureOrderCommand(
    Guid LoanId,
    decimal Amount
) : IRequest<Result<PaymentOrderDto>>, IIdempotentCommand
{
    public string IdempotencyKey => $"vc-foreclosure-{LoanId}";
}

/// <summary>
/// Admin-initiated dispute evidence submission. Persists the chosen evidence
/// document on the dispute and forwards the contest payload to Razorpay
/// (<c>PUT /v1/disputes/{id}/contest</c>). Phase 02 §14.3.
/// </summary>
public record SubmitDisputeEvidenceCommand(
    Guid DisputeId,
    Guid EvidenceDocumentId,
    string? Summary = null,
    string? CustomerCommunication = null,
    string? Note = null
) : IRequest<Result>, ITransactionalCommand;

/// <summary>
/// Admin-only escalation of a dispute (internal audit only — no Razorpay call).
/// Phase 02 §14.3.
/// </summary>
public record EscalateDisputeCommand(
    Guid DisputeId,
    string Note
) : IRequest<Result>;

/// <summary>
/// Re-runs the webhook dispatcher against a previously-failed
/// <c>WebhookEvent</c> row (admin-driven). Phase 02 §10.5.
/// </summary>
public record RetryWebhookEventCommand(
    Guid WebhookEventId
) : IRequest<Result>;

/// <summary>
/// Force-skips a failed <c>WebhookEvent</c> with an audit note. Phase 02 §10.5.
/// </summary>
public record MarkWebhookEventResolvedCommand(
    Guid WebhookEventId,
    string Note
) : IRequest<Result>;

/// <summary>
/// Re-fetches the Razorpay hosted authorisation URL for an in-flight auto-debit
/// mandate (status <c>Created</c> or <c>Authenticated</c>) without creating a
/// new Razorpay subscription. Drives the "Resume setup" button on
/// <c>AutoDebitSetup.razor</c>. Phase 03 §22.2 (B2).
/// </summary>
public record ResumeAutoDebitSetupCommand(
    Guid LoanId
) : IRequest<Result<AutoDebitSetupDto>>;

/// <summary>
/// Records a manual top-up entry on the merchant funding ledger (admin
/// flow — operator confirms the wire/UPI top-up arrived in the Razorpay
/// account). Phase 03 §20.2 (A13), §23.5.
/// </summary>
public record RecordFundingTopUpCommand(
    DateTime OccurredAt,
    decimal Amount,
    string Source,
    string? ReferenceId,
    string? Notes
) : IRequest<Result<FundingLedgerEntryDto>>, ITransactionalCommand;
