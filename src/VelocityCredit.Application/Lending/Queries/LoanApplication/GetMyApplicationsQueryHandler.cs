using MediatR;
using Microsoft.Extensions.Logging;
using VelocityCredit.Application.Abstractions;
using VelocityCredit.Application.Common;
using VelocityCredit.Contracts.Common;
using VelocityCredit.Contracts.Lending;

namespace VelocityCredit.Application.Lending.Queries.LoanApplication;

/// <summary>Retrieves paged list of the current borrower's applications.</summary>
public class GetMyApplicationsQueryHandler
    : BaseCommandHandler, IRequestHandler<GetMyApplicationsQuery, PagedResult<LoanApplicationSummaryDto>>
{
    private readonly IUnitOfWork _unitOfWork;

    public GetMyApplicationsQueryHandler(
        IUnitOfWork unitOfWork,
        ICurrentUser currentUser,
        ILogger<GetMyApplicationsQueryHandler> logger)
        : base(currentUser, logger)
    {
        _unitOfWork = unitOfWork;
    }

    public async Task<PagedResult<LoanApplicationSummaryDto>> Handle(
        GetMyApplicationsQuery request,
        CancellationToken cancellationToken)
    {
        var userId = GetCurrentUserId("get my applications");

        var borrower = await _unitOfWork.Borrowers.GetByUserIdAsync(userId, cancellationToken);
        if (borrower is null)
            return PagedResult<LoanApplicationSummaryDto>.Create([], request.PageNumber, request.PageSize, 0);

        var (items, totalCount) = await _unitOfWork.LoanApplications.GetByBorrowerIdAsync(
            borrower.Id, request.Status, request.PageNumber, request.PageSize, cancellationToken);

        var dtos = items.Select(a => a.ToSummaryDto()).ToList();
        return PagedResult<LoanApplicationSummaryDto>.Create(dtos, request.PageNumber, request.PageSize, totalCount);
    }
}
