using MediatR;
using VelocityCredit.Application.Common;
using VelocityCredit.Contracts.Payments;
using VelocityCredit.Domain.Enums;

namespace VelocityCredit.Application.Payments.Queries;

/// <summary>
/// Returns the extended auto-debit mandate status (with charge counters,
/// next-debit date, etc.) used by the borrower's <c>AutoDebitStatus.razor</c>
/// screen. Phase 03 §22.3.
/// </summary>
public record GetAutoDebitMandateStatusQuery(Guid LoanId)
    : IRequest<Result<AutoDebitMandateStatusDto>>;

/// <summary>
/// Returns a paginated list of auto-debit charges for a loan, suitable for the
/// borrower's charge-history table. Phase 03 §22.3.
/// </summary>
public record GetAutoDebitChargesQuery(
    Guid LoanId,
    int PageNumber,
    int PageSize) : IRequest<Result<PagedAutoDebitChargesResult>>;

/// <summary>Paged result for the borrower auto-debit charges list.</summary>
public record PagedAutoDebitChargesResult(
    IReadOnlyList<AutoDebitChargeDto> Items,
    int TotalCount,
    int PageNumber,
    int PageSize);

/// <summary>
/// Returns all refunds (any status) for a payment. Used by the borrower's
/// <c>PaymentDetail</c> drill-down and the admin refund drawer. Phase 03 §22.5.
/// </summary>
public record GetPaymentRefundsQuery(Guid PaymentId)
    : IRequest<Result<IReadOnlyList<RefundDto>>>;

/// <summary>
/// Admin-side paginated refund list across all payments. Phase 03 §20.2 (A6).
/// </summary>
public record ListRefundsQuery(
    RefundStatus? Status,
    DateTime? InitiatedFrom,
    DateTime? InitiatedTo,
    int PageNumber,
    int PageSize) : IRequest<Result<PagedRefundsResult>>;

/// <summary>Paged result for the admin refunds list.</summary>
public record PagedRefundsResult(
    IReadOnlyList<RefundDto> Items,
    int TotalCount,
    int PageNumber,
    int PageSize);

/// <summary>Returns full detail for a single refund. Phase 03 §20.2 (A7).</summary>
public record GetRefundByIdQuery(Guid RefundId) : IRequest<Result<RefundDto>>;

/// <summary>
/// Admin-side paginated dispute list. Phase 03 §20.2 (A8).
/// </summary>
public record ListDisputesQuery(
    DisputeStatus? Status,
    DateTime? RaisedFrom,
    DateTime? RaisedTo,
    int PageNumber,
    int PageSize) : IRequest<Result<PagedDisputesResult>>;

/// <summary>Paged result for the admin disputes list.</summary>
public record PagedDisputesResult(
    IReadOnlyList<DisputeDto> Items,
    int TotalCount,
    int PageNumber,
    int PageSize);

/// <summary>Returns full detail for a single dispute. Phase 03 §20.2 (A9).</summary>
public record GetDisputeByIdQuery(Guid DisputeId) : IRequest<Result<DisputeDto>>;

/// <summary>
/// Admin-side paginated funding ledger list. Phase 03 §20.2 (A12).
/// </summary>
public record ListFundingLedgerQuery(
    FundingDirection? Direction,
    DateTime? OccurredFrom,
    DateTime? OccurredTo,
    int PageNumber,
    int PageSize) : IRequest<Result<PagedFundingLedgerResult>>;

/// <summary>Paged result for the admin funding ledger list.</summary>
public record PagedFundingLedgerResult(
    IReadOnlyList<FundingLedgerEntryDto> Items,
    int TotalCount,
    int PageNumber,
    int PageSize);

/// <summary>
/// Returns the KPI strip for the admin funding ledger page (current balance,
/// 30-day disbursed/topped-up, 7-day average, projected runway).
/// Phase 03 §20.2 (A14), §23.5.
/// </summary>
public record GetFundingBalanceQuery() : IRequest<Result<FundingBalanceSnapshotDto>>;

/// <summary>
/// Returns the read-only Razorpay settings snapshot for the admin diagnostics
/// page. Phase 03 §20.2 (A15), §23.6.
/// </summary>
public record GetRazorpaySettingsQuery() : IRequest<Result<RazorpaySettingsDto>>;

/// <summary>
/// Returns the canonical list of reconciliation lanes for the admin
/// reconciliation lane filter dropdown. Phase 03 §20.2 (A16).
/// </summary>
public record ListReconciliationLanesQuery()
    : IRequest<Result<IReadOnlyList<ReconciliationLaneDto>>>;
