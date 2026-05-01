using MediatR;
using VelocityCredit.Application.Common;
using VelocityCredit.Contracts.Payments;
using VelocityCredit.Domain.Enums;

namespace VelocityCredit.Application.Payments.Queries;

/// <summary>Returns a paged list of payments, optionally filtered by loan and status.</summary>
public record GetPaymentHistoryQuery(
    Guid? LoanId,
    PaymentStatus? Status,
    int PageNumber,
    int PageSize
) : IRequest<Result<PagedPaymentResult>>;

/// <summary>Paged result set for payment history.</summary>
public record PagedPaymentResult(
    IReadOnlyList<PaymentSummaryDto> Items,
    int TotalCount,
    int PageNumber,
    int PageSize);

/// <summary>Returns full detail for a single payment.</summary>
public record GetPaymentByIdQuery(Guid PaymentId) : IRequest<Result<PaymentDetailDto>>;

/// <summary>Returns the disbursement transfer status for a loan.</summary>
public record GetDisbursementStatusQuery(Guid LoanId) : IRequest<Result<DisbursementTransferDto>>;

/// <summary>Returns the active auto-debit mandate for a loan.</summary>
public record GetAutoDebitStatusQuery(Guid LoanId) : IRequest<Result<AutoDebitMandateDto>>;

/// <summary>Returns a payment receipt suitable for PDF generation.</summary>
public record GetPaymentReceiptQuery(Guid PaymentId) : IRequest<Result<PaymentReceiptDto>>;

/// <summary>
/// Paged list of inbound Razorpay webhook envelopes for the admin Webhook Inbox.
/// Phase 02 §10.5.
/// </summary>
public record ListWebhookEventsQuery(
    WebhookEventStatus? Status,
    string? EventType,
    DateTime? ReceivedFrom,
    DateTime? ReceivedTo,
    int PageNumber,
    int PageSize
) : IRequest<Result<PagedWebhookEventResult>>;

/// <summary>Paged result set for the admin Webhook Inbox.</summary>
public record PagedWebhookEventResult(
    IReadOnlyList<WebhookEventSummaryDto> Items,
    int TotalCount,
    int PageNumber,
    int PageSize);

/// <summary>
/// Full detail for a single webhook event including the verified raw body.
/// Phase 02 §10.5.
/// </summary>
public record GetWebhookEventDetailQuery(Guid WebhookEventId)
    : IRequest<Result<WebhookEventDetailDto>>;
