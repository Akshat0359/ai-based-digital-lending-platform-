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
