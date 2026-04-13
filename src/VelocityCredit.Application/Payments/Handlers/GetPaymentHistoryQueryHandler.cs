using MediatR;
using Microsoft.Extensions.Logging;
using VelocityCredit.Application.Abstractions;
using VelocityCredit.Application.Common;
using VelocityCredit.Application.Payments.Queries;

namespace VelocityCredit.Application.Payments.Handlers;

/// <summary>Returns a paged list of payments for the current borrower.</summary>
public class GetPaymentHistoryQueryHandler
    : BaseCommandHandler, IRequestHandler<GetPaymentHistoryQuery, Result<PagedPaymentResult>>
{
    private readonly IUnitOfWork _unitOfWork;

    public GetPaymentHistoryQueryHandler(
        IUnitOfWork unitOfWork,
        ICurrentUser currentUser,
        ILogger<GetPaymentHistoryQueryHandler> logger)
        : base(currentUser, logger)
    {
        _unitOfWork = unitOfWork;
    }

    public async Task<Result<PagedPaymentResult>> Handle(
        GetPaymentHistoryQuery request,
        CancellationToken cancellationToken)
    {
        var userId = GetCurrentUserId("get payment history");

        var borrower = await _unitOfWork.Borrowers.GetByUserIdAsync(userId, cancellationToken);
        if (borrower is null)
        {
            return Result<PagedPaymentResult>.Success(
                new PagedPaymentResult([], 0, request.PageNumber, request.PageSize));
        }

        var (items, totalCount) = await _unitOfWork.Payments.GetByBorrowerIdAsync(
            borrower.Id, request.LoanId, request.Status, request.PageNumber, request.PageSize, cancellationToken);

        var dtos = items.Select(p => p.ToSummaryDto()).ToList();

        return Result<PagedPaymentResult>.Success(
            new PagedPaymentResult(dtos, totalCount, request.PageNumber, request.PageSize));
    }
}
