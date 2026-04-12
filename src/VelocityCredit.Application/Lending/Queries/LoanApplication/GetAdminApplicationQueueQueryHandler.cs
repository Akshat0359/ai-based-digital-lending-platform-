using MediatR;
using Microsoft.Extensions.Logging;
using VelocityCredit.Application.Abstractions;
using VelocityCredit.Application.Common;
using VelocityCredit.Contracts.Common;
using VelocityCredit.Contracts.Lending;

namespace VelocityCredit.Application.Lending.Queries.LoanApplication;

/// <summary>Retrieves the admin application review queue with filtering and sorting.</summary>
public class GetAdminApplicationQueueQueryHandler
    : BaseCommandHandler, IRequestHandler<GetAdminApplicationQueueQuery, PagedResult<LoanApplicationSummaryDto>>
{
    private readonly IUnitOfWork _unitOfWork;

    public GetAdminApplicationQueueQueryHandler(
        IUnitOfWork unitOfWork,
        ICurrentUser currentUser,
        ILogger<GetAdminApplicationQueueQueryHandler> logger)
        : base(currentUser, logger)
    {
        _unitOfWork = unitOfWork;
    }

    public async Task<PagedResult<LoanApplicationSummaryDto>> Handle(
        GetAdminApplicationQueueQuery request,
        CancellationToken cancellationToken)
    {
        GetCurrentUserId("get admin application queue"); // Ensures admin is authenticated

        var (items, totalCount) = await _unitOfWork.LoanApplications.GetPendingForReviewAsync(
            request.Status,
            request.DateFrom,
            request.DateTo,
            request.MinAmount,
            request.MaxAmount,
            request.SortBy,
            request.Ascending,
            request.PageNumber,
            request.PageSize,
            cancellationToken);

        var dtos = items.Select(a => a.ToSummaryDto()).ToList();
        return PagedResult<LoanApplicationSummaryDto>.Create(dtos, request.PageNumber, request.PageSize, totalCount);
    }
}
