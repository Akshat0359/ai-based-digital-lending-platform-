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
public record ProcessWebhookCommand(
    string RawBody,
    string SignatureHeader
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

/// <summary>Initiates a refund for a captured payment.</summary>
public record InitiateRefundCommand(
    Guid PaymentId,
    decimal? Amount,
    string Reason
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
