using MediatR;
using Microsoft.Extensions.Logging;
using VelocityCredit.Application.Abstractions;
using VelocityCredit.Application.Common;
using VelocityCredit.Contracts.Common;
using VelocityCredit.Contracts.Lending;

namespace VelocityCredit.Application.Lending.Queries.Loan;

/// <summary>Retrieves paged list of the current borrower's loans.</summary>
public class GetMyLoansQueryHandler
    : BaseCommandHandler, IRequestHandler<GetMyLoansQuery, PagedResult<LoanSummaryDto>>
{
    private readonly IUnitOfWork _unitOfWork;

    public GetMyLoansQueryHandler(
        IUnitOfWork unitOfWork,
        ICurrentUser currentUser,
        ILogger<GetMyLoansQueryHandler> logger)
        : base(currentUser, logger)
    {
        _unitOfWork = unitOfWork;
    }

    public async Task<PagedResult<LoanSummaryDto>> Handle(
        GetMyLoansQuery request,
        CancellationToken cancellationToken)
    {
        var userId = GetCurrentUserId("get my loans");

        var borrower = await _unitOfWork.Borrowers.GetByUserIdAsync(userId, cancellationToken);
        if (borrower is null)
            return PagedResult<LoanSummaryDto>.Create([], request.PageNumber, request.PageSize, 0);

        var (items, totalCount) = await _unitOfWork.Loans.GetByBorrowerIdAsync(
            borrower.Id, request.Status, request.PageNumber, request.PageSize, cancellationToken);

        var dtos = items.Select(l => l.ToSummaryDto()).ToList();
        return PagedResult<LoanSummaryDto>.Create(dtos, request.PageNumber, request.PageSize, totalCount);
    }
}
