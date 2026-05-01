using MediatR;
using Microsoft.Extensions.Logging;
using VelocityCredit.Application.Abstractions;
using VelocityCredit.Application.Common;
using VelocityCredit.Application.Payments.Queries;
using VelocityCredit.Contracts.Payments;
using VelocityCredit.Domain.Entities.Payments;
using VelocityCredit.SharedKernel.Constants;

namespace VelocityCredit.Application.Payments.Handlers;

/// <summary>
/// Phase 03 §22.3 — extended auto-debit mandate status (charge counters,
/// next-debit date, consent doc) for the borrower's <c>AutoDebitStatus.razor</c>.
/// </summary>
public class GetAutoDebitMandateStatusQueryHandler
    : BaseCommandHandler, IRequestHandler<GetAutoDebitMandateStatusQuery, Result<AutoDebitMandateStatusDto>>
{
    private readonly IUnitOfWork _unitOfWork;

    public GetAutoDebitMandateStatusQueryHandler(
        IUnitOfWork unitOfWork,
        ICurrentUser currentUser,
        ILogger<GetAutoDebitMandateStatusQueryHandler> logger)
        : base(currentUser, logger)
    {
        _unitOfWork = unitOfWork;
    }

    public async Task<Result<AutoDebitMandateStatusDto>> Handle(
        GetAutoDebitMandateStatusQuery request,
        CancellationToken cancellationToken)
    {
        var userId = GetCurrentUserId("get auto-debit mandate status");

        var loan = await _unitOfWork.Loans.GetByIdAsync(request.LoanId, cancellationToken);
        if (loan is null)
            return Result<AutoDebitMandateStatusDto>.Failure("Loan not found");

        var borrower = await _unitOfWork.Borrowers.GetByUserIdAsync(userId, cancellationToken);
        if (borrower is null || loan.BorrowerId != borrower.Id)
            return Result<AutoDebitMandateStatusDto>.Failure("Loan not found");

        var mandate = await _unitOfWork.AutoDebitMandates.GetLatestByLoanIdAsync(
            request.LoanId, cancellationToken);
        if (mandate is null)
            return Result<AutoDebitMandateStatusDto>.Failure("Auto-debit mandate not found for this loan");

        return Result<AutoDebitMandateStatusDto>.Success(mandate.ToStatusDto());
    }
}

/// <summary>
/// Phase 03 §22.3 — paginated auto-debit charge history for the borrower.
/// </summary>
public class GetAutoDebitChargesQueryHandler
    : BaseCommandHandler, IRequestHandler<GetAutoDebitChargesQuery, Result<PagedAutoDebitChargesResult>>
{
    private readonly IUnitOfWork _unitOfWork;

    public GetAutoDebitChargesQueryHandler(
        IUnitOfWork unitOfWork,
        ICurrentUser currentUser,
        ILogger<GetAutoDebitChargesQueryHandler> logger)
        : base(currentUser, logger)
    {
        _unitOfWork = unitOfWork;
    }

    public async Task<Result<PagedAutoDebitChargesResult>> Handle(
        GetAutoDebitChargesQuery request,
        CancellationToken cancellationToken)
    {
        var userId = GetCurrentUserId("list auto-debit charges");

        var loan = await _unitOfWork.Loans.GetByIdAsync(request.LoanId, cancellationToken);
        if (loan is null)
            return Result<PagedAutoDebitChargesResult>.Failure("Loan not found");

        var borrower = await _unitOfWork.Borrowers.GetByUserIdAsync(userId, cancellationToken);
        if (borrower is null || loan.BorrowerId != borrower.Id)
            return Result<PagedAutoDebitChargesResult>.Failure("Loan not found");

        var pageNumber = request.PageNumber < 1 ? 1 : request.PageNumber;
        var pageSize = request.PageSize switch
        {
            < 1 => 20,
            > 100 => 100,
            _ => request.PageSize,
        };

        var (items, total) = await _unitOfWork.Payments.GetByLoanIdAndTypeAsync(
            request.LoanId,
            Domain.Enums.PaymentType.AutoDebit,
            pageNumber,
            pageSize,
            cancellationToken);

        // Resolve installment numbers in a single batch — auto-debit charges
        // are always tied to a specific EMI (no foreclosure short-circuit).
        var loanEmis = await _unitOfWork.Emis.GetByLoanIdAsync(request.LoanId, cancellationToken);
        var emiMap = loanEmis.ToDictionary(e => e.Id, e => e.InstallmentNumber);

        var dtoItems = items.Select(p =>
            p.ToChargeDto(p.EmiId.HasValue && emiMap.TryGetValue(p.EmiId.Value, out var n) ? n : null)).ToList();

        return Result<PagedAutoDebitChargesResult>.Success(
            new PagedAutoDebitChargesResult(dtoItems, total, pageNumber, pageSize));
    }
}

/// <summary>
/// Phase 03 §22.5 — refunds list for a single payment. Used by the borrower
/// payment detail screen and the admin refund drawer. Ownership is enforced
/// via the parent payment's loan/borrower link when the caller is a borrower;
/// admin endpoints bypass this check via authorization policy.
/// </summary>
public class GetPaymentRefundsQueryHandler
    : BaseCommandHandler, IRequestHandler<GetPaymentRefundsQuery, Result<IReadOnlyList<RefundDto>>>
{
    private readonly IUnitOfWork _unitOfWork;

    public GetPaymentRefundsQueryHandler(
        IUnitOfWork unitOfWork,
        ICurrentUser currentUser,
        ILogger<GetPaymentRefundsQueryHandler> logger)
        : base(currentUser, logger)
    {
        _unitOfWork = unitOfWork;
    }

    public async Task<Result<IReadOnlyList<RefundDto>>> Handle(
        GetPaymentRefundsQuery request,
        CancellationToken cancellationToken)
    {
        var userId = GetCurrentUserId("list payment refunds");

        var payment = await _unitOfWork.Payments.GetByIdAsync(request.PaymentId, cancellationToken);
        if (payment is null)
            return Result<IReadOnlyList<RefundDto>>.Failure("Payment not found");

        // Borrower-tenancy enforcement (Phase 03 §22.5 / WS-5):
        // PaymentsController is only protected by Payments.ManageOwn (auth-only),
        // so without an explicit ownership check any authenticated borrower
        // could enumerate another borrower's refund history with a guessed
        // payment GUID. Admin callers (AdminPaymentsController) bypass the
        // check because the controller is policy-gated and admins by design
        // can read any payment's refunds.
        if (!CurrentUser.IsInRole(RoleNames.Administrator)
            && !CurrentUser.IsInRole(RoleNames.SuperAdmin))
        {
            var loan = await _unitOfWork.Loans.GetByIdAsync(payment.LoanId, cancellationToken);
            if (loan is null)
                return Result<IReadOnlyList<RefundDto>>.Failure("Payment not found");

            var borrower = await _unitOfWork.Borrowers.GetByUserIdAsync(userId, cancellationToken);
            if (borrower is null || loan.BorrowerId != borrower.Id)
            {
                // Same opaque error as "not found" so the endpoint cannot be
                // used to confirm whether a given payment id exists.
                return Result<IReadOnlyList<RefundDto>>.Failure("Payment not found");
            }
        }

        var refunds = await _unitOfWork.Refunds.GetByPaymentIdAsync(request.PaymentId, cancellationToken);
        var dto = (IReadOnlyList<RefundDto>)refunds.Select(r => r.ToDto()).ToList();
        return Result<IReadOnlyList<RefundDto>>.Success(dto);
    }
}

/// <summary>Phase 03 §20.2 (A6) — admin paginated refund list.</summary>
public class ListRefundsQueryHandler
    : BaseCommandHandler, IRequestHandler<ListRefundsQuery, Result<PagedRefundsResult>>
{
    private readonly IUnitOfWork _unitOfWork;

    public ListRefundsQueryHandler(
        IUnitOfWork unitOfWork,
        ICurrentUser currentUser,
        ILogger<ListRefundsQueryHandler> logger)
        : base(currentUser, logger)
    {
        _unitOfWork = unitOfWork;
    }

    public async Task<Result<PagedRefundsResult>> Handle(
        ListRefundsQuery request,
        CancellationToken cancellationToken)
    {
        var pageNumber = request.PageNumber < 1 ? 1 : request.PageNumber;
        var pageSize = request.PageSize switch
        {
            < 1 => 25,
            > 200 => 200,
            _ => request.PageSize,
        };

        var (items, total) = await _unitOfWork.Refunds.ListAsync(
            request.Status,
            request.InitiatedFrom,
            request.InitiatedTo,
            pageNumber,
            pageSize,
            cancellationToken);

        var dto = items.Select(r => r.ToDto()).ToList();
        return Result<PagedRefundsResult>.Success(
            new PagedRefundsResult(dto, total, pageNumber, pageSize));
    }
}

/// <summary>Phase 03 §20.2 (A7) — admin refund detail.</summary>
public class GetRefundByIdQueryHandler
    : BaseCommandHandler, IRequestHandler<GetRefundByIdQuery, Result<RefundDto>>
{
    private readonly IUnitOfWork _unitOfWork;

    public GetRefundByIdQueryHandler(
        IUnitOfWork unitOfWork,
        ICurrentUser currentUser,
        ILogger<GetRefundByIdQueryHandler> logger)
        : base(currentUser, logger)
    {
        _unitOfWork = unitOfWork;
    }

    public async Task<Result<RefundDto>> Handle(
        GetRefundByIdQuery request,
        CancellationToken cancellationToken)
    {
        var refund = await _unitOfWork.Refunds.GetByIdAsync(request.RefundId, cancellationToken);
        if (refund is null)
            return Result<RefundDto>.Failure("Refund not found");

        return Result<RefundDto>.Success(refund.ToDto());
    }
}

/// <summary>Phase 03 §20.2 (A8) — admin paginated dispute list.</summary>
public class ListDisputesQueryHandler
    : BaseCommandHandler, IRequestHandler<ListDisputesQuery, Result<PagedDisputesResult>>
{
    private readonly IUnitOfWork _unitOfWork;

    public ListDisputesQueryHandler(
        IUnitOfWork unitOfWork,
        ICurrentUser currentUser,
        ILogger<ListDisputesQueryHandler> logger)
        : base(currentUser, logger)
    {
        _unitOfWork = unitOfWork;
    }

    public async Task<Result<PagedDisputesResult>> Handle(
        ListDisputesQuery request,
        CancellationToken cancellationToken)
    {
        var pageNumber = request.PageNumber < 1 ? 1 : request.PageNumber;
        var pageSize = request.PageSize switch
        {
            < 1 => 25,
            > 200 => 200,
            _ => request.PageSize,
        };

        var (items, total) = await _unitOfWork.Disputes.ListAsync(
            request.Status,
            request.RaisedFrom,
            request.RaisedTo,
            pageNumber,
            pageSize,
            cancellationToken);

        var dto = items.Select(d => d.ToDto()).ToList();
        return Result<PagedDisputesResult>.Success(
            new PagedDisputesResult(dto, total, pageNumber, pageSize));
    }
}

/// <summary>Phase 03 §20.2 (A9) — admin dispute detail.</summary>
public class GetDisputeByIdQueryHandler
    : BaseCommandHandler, IRequestHandler<GetDisputeByIdQuery, Result<DisputeDto>>
{
    private readonly IUnitOfWork _unitOfWork;

    public GetDisputeByIdQueryHandler(
        IUnitOfWork unitOfWork,
        ICurrentUser currentUser,
        ILogger<GetDisputeByIdQueryHandler> logger)
        : base(currentUser, logger)
    {
        _unitOfWork = unitOfWork;
    }

    public async Task<Result<DisputeDto>> Handle(
        GetDisputeByIdQuery request,
        CancellationToken cancellationToken)
    {
        var dispute = await _unitOfWork.Disputes.GetByIdAsync(request.DisputeId, cancellationToken);
        if (dispute is null)
            return Result<DisputeDto>.Failure("Dispute not found");

        return Result<DisputeDto>.Success(dispute.ToDto());
    }
}

/// <summary>Phase 03 §20.2 (A12) — admin paginated funding ledger list.</summary>
public class ListFundingLedgerQueryHandler
    : BaseCommandHandler, IRequestHandler<ListFundingLedgerQuery, Result<PagedFundingLedgerResult>>
{
    private readonly IUnitOfWork _unitOfWork;

    public ListFundingLedgerQueryHandler(
        IUnitOfWork unitOfWork,
        ICurrentUser currentUser,
        ILogger<ListFundingLedgerQueryHandler> logger)
        : base(currentUser, logger)
    {
        _unitOfWork = unitOfWork;
    }

    public async Task<Result<PagedFundingLedgerResult>> Handle(
        ListFundingLedgerQuery request,
        CancellationToken cancellationToken)
    {
        var pageNumber = request.PageNumber < 1 ? 1 : request.PageNumber;
        var pageSize = request.PageSize switch
        {
            < 1 => 25,
            > 200 => 200,
            _ => request.PageSize,
        };

        var (items, total) = await _unitOfWork.MerchantFundingLedger.ListAsync(
            request.Direction,
            request.OccurredFrom,
            request.OccurredTo,
            pageNumber,
            pageSize,
            cancellationToken);

        var dto = items.Select(e => e.ToDto()).ToList();
        return Result<PagedFundingLedgerResult>.Success(
            new PagedFundingLedgerResult(dto, total, pageNumber, pageSize));
    }
}
