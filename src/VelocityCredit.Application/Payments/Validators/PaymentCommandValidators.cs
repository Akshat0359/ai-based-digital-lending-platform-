using FluentValidation;
using VelocityCredit.Application.Common.Validators;
using VelocityCredit.Application.Payments.Commands;

namespace VelocityCredit.Application.Payments.Validators;

/// <summary>Validates <see cref="CreatePaymentOrderCommand"/>.</summary>
public class CreatePaymentOrderCommandValidator : AbstractValidator<CreatePaymentOrderCommand>
{
    public CreatePaymentOrderCommandValidator()
    {
        RuleFor(x => x.LoanId).NotEmpty().WithMessage("Loan ID is required");
        RuleFor(x => x.EmiId).NotEmpty().WithMessage("EMI ID is required");
        RuleFor(x => x.Amount).GreaterThan(0).WithMessage("Payment amount must be greater than zero");
    }
}

/// <summary>Validates <see cref="VerifyPaymentCommand"/>.</summary>
public class VerifyPaymentCommandValidator : AbstractValidator<VerifyPaymentCommand>
{
    public VerifyPaymentCommandValidator()
    {
        RuleFor(x => x.RazorpayOrderId).NotEmpty().WithMessage("Razorpay order ID is required");
        RuleFor(x => x.RazorpayPaymentId).NotEmpty().WithMessage("Razorpay payment ID is required");
        RuleFor(x => x.RazorpaySignature).NotEmpty().WithMessage("Razorpay signature is required");
    }
}

/// <summary>Validates <see cref="ProcessWebhookCommand"/>.</summary>
public class ProcessWebhookCommandValidator : AbstractValidator<ProcessWebhookCommand>
{
    public ProcessWebhookCommandValidator()
    {
        RuleFor(x => x.RawBody).NotEmpty().WithMessage("Webhook body is required");
        RuleFor(x => x.SignatureHeader).NotEmpty().WithMessage("Signature header is required");
    }
}

/// <summary>Validates <see cref="InitiateDisbursementCommand"/>.</summary>
public class InitiateDisbursementCommandValidator : AbstractValidator<InitiateDisbursementCommand>
{
    public InitiateDisbursementCommandValidator()
    {
        RuleFor(x => x.LoanId).NotEmpty().WithMessage("Loan ID is required");
        RuleFor(x => x.BeneficiaryIfsc).ValidIndianIfsc();
        RuleFor(x => x.BeneficiaryAccountNumber).ValidBankAccountNumber();
        RuleFor(x => x.BeneficiaryName)
            .NotEmpty().WithMessage("Beneficiary name is required")
            .MaximumLength(200).WithMessage("Beneficiary name cannot exceed 200 characters");
    }
}

/// <summary>Validates <see cref="SetupAutoDebitCommand"/>.</summary>
public class SetupAutoDebitCommandValidator : AbstractValidator<SetupAutoDebitCommand>
{
    public SetupAutoDebitCommandValidator()
    {
        RuleFor(x => x.LoanId).NotEmpty().WithMessage("Loan ID is required");
    }
}

/// <summary>Validates <see cref="CancelAutoDebitCommand"/>.</summary>
public class CancelAutoDebitCommandValidator : AbstractValidator<CancelAutoDebitCommand>
{
    public CancelAutoDebitCommandValidator()
    {
        RuleFor(x => x.MandateId).NotEmpty().WithMessage("Mandate ID is required");
    }
}

/// <summary>Validates <see cref="PauseAutoDebitCommand"/> — Phase 02 §18.2.</summary>
public class PauseAutoDebitCommandValidator : AbstractValidator<PauseAutoDebitCommand>
{
    public PauseAutoDebitCommandValidator()
    {
        RuleFor(x => x.MandateId).NotEmpty().WithMessage("Mandate ID is required");
        RuleFor(x => x.Reason)
            .MaximumLength(512).WithMessage("Reason cannot exceed 512 characters")
            .When(x => !string.IsNullOrEmpty(x.Reason));
    }
}

/// <summary>Validates <see cref="ResumeAutoDebitCommand"/> — Phase 02 §18.2.</summary>
public class ResumeAutoDebitCommandValidator : AbstractValidator<ResumeAutoDebitCommand>
{
    public ResumeAutoDebitCommandValidator()
    {
        RuleFor(x => x.MandateId).NotEmpty().WithMessage("Mandate ID is required");
    }
}

/// <summary>Validates <see cref="InitiateRefundCommand"/>.</summary>
public class InitiateRefundCommandValidator : AbstractValidator<InitiateRefundCommand>
{
    public InitiateRefundCommandValidator()
    {
        RuleFor(x => x.PaymentId).NotEmpty().WithMessage("Payment ID is required");
        RuleFor(x => x.Amount).GreaterThan(0).When(x => x.Amount.HasValue)
            .WithMessage("Refund amount must be positive");
        RuleFor(x => x.Reason)
            .NotEmpty().WithMessage("Refund reason is required")
            .MaximumLength(500).WithMessage("Refund reason cannot exceed 500 characters");
    }
}

/// <summary>Validates <see cref="CompleteForeclosurePaymentCommand"/>.</summary>
public class CompleteForeclosurePaymentCommandValidator : AbstractValidator<CompleteForeclosurePaymentCommand>
{
    public CompleteForeclosurePaymentCommandValidator()
    {
        RuleFor(x => x.LoanId).NotEmpty().WithMessage("Loan ID is required");
        RuleFor(x => x.RazorpayPaymentId).NotEmpty().WithMessage("Razorpay payment ID is required");
        RuleFor(x => x.RazorpaySignature).NotEmpty().WithMessage("Razorpay signature is required");
    }
}

/// <summary>Validates <see cref="CreateForeclosureOrderCommand"/>.</summary>
public class CreateForeclosureOrderCommandValidator : AbstractValidator<CreateForeclosureOrderCommand>
{
    public CreateForeclosureOrderCommandValidator()
    {
        RuleFor(x => x.LoanId).NotEmpty().WithMessage("Loan ID is required");
        RuleFor(x => x.Amount).GreaterThan(0).WithMessage("Foreclosure amount must be greater than zero");
    }
}

/// <summary>Validates <see cref="SubmitDisputeEvidenceCommand"/> — Phase 02 §18.2.</summary>
public class SubmitDisputeEvidenceCommandValidator : AbstractValidator<SubmitDisputeEvidenceCommand>
{
    public SubmitDisputeEvidenceCommandValidator()
    {
        RuleFor(x => x.DisputeId).NotEmpty().WithMessage("Dispute ID is required");
        RuleFor(x => x.EvidenceDocumentId).NotEmpty().WithMessage("Evidence document ID is required");
        RuleFor(x => x.Summary).MaximumLength(2000)
            .When(x => !string.IsNullOrEmpty(x.Summary))
            .WithMessage("Summary cannot exceed 2000 characters");
        RuleFor(x => x.CustomerCommunication).MaximumLength(2000)
            .When(x => !string.IsNullOrEmpty(x.CustomerCommunication))
            .WithMessage("Customer communication cannot exceed 2000 characters");
        RuleFor(x => x.Note).MaximumLength(512)
            .When(x => !string.IsNullOrEmpty(x.Note))
            .WithMessage("Note cannot exceed 512 characters");
    }
}

/// <summary>Validates <see cref="EscalateDisputeCommand"/> — Phase 02 §18.2.</summary>
public class EscalateDisputeCommandValidator : AbstractValidator<EscalateDisputeCommand>
{
    public EscalateDisputeCommandValidator()
    {
        RuleFor(x => x.DisputeId).NotEmpty().WithMessage("Dispute ID is required");
        RuleFor(x => x.Note)
            .NotEmpty().WithMessage("Escalation note is required")
            .MaximumLength(512).WithMessage("Note cannot exceed 512 characters");
    }
}

/// <summary>Validates <see cref="RetryWebhookEventCommand"/> — Phase 02 §10.5.</summary>
public class RetryWebhookEventCommandValidator : AbstractValidator<RetryWebhookEventCommand>
{
    public RetryWebhookEventCommandValidator()
    {
        RuleFor(x => x.WebhookEventId).NotEmpty().WithMessage("Webhook event ID is required");
    }
}

/// <summary>Validates <see cref="MarkWebhookEventResolvedCommand"/> — Phase 02 §10.5.</summary>
public class MarkWebhookEventResolvedCommandValidator : AbstractValidator<MarkWebhookEventResolvedCommand>
{
    public MarkWebhookEventResolvedCommandValidator()
    {
        RuleFor(x => x.WebhookEventId).NotEmpty().WithMessage("Webhook event ID is required");
        RuleFor(x => x.Note)
            .NotEmpty().WithMessage("Audit note is required")
            .MaximumLength(512).WithMessage("Note cannot exceed 512 characters");
    }
}
