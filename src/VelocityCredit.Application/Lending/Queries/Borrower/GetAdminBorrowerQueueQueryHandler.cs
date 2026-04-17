using MediatR;
using Microsoft.Extensions.Logging;
using VelocityCredit.Application.Abstractions;
using VelocityCredit.Application.Common;
using VelocityCredit.Contracts.Common;
using VelocityCredit.Contracts.Lending;

namespace VelocityCredit.Application.Lending.Queries.Borrower;

/// <summary>
/// Handles <see cref="GetAdminBorrowerQueueQuery"/> by delegating to the borrower
/// repository and projecting results into <see cref="BorrowerSummaryDto"/>.
/// </summary>
public class GetAdminBorrowerQueueQueryHandler
    : BaseCommandHandler, IRequestHandler<GetAdminBorrowerQueueQuery, PagedResult<BorrowerSummaryDto>>
{
    private readonly IUnitOfWork _unitOfWork;

    public GetAdminBorrowerQueueQueryHandler(
        IUnitOfWork unitOfWork,
        ICurrentUser currentUser,
        ILogger<GetAdminBorrowerQueueQueryHandler> logger)
        : base(currentUser, logger)
    {
        _unitOfWork = unitOfWork;
    }

    public async Task<PagedResult<BorrowerSummaryDto>> Handle(
        GetAdminBorrowerQueueQuery request,
        CancellationToken cancellationToken)
    {
        GetCurrentUserId("get admin borrower queue"); // ensure admin is authenticated

        var pageNumber = Math.Max(1, request.PageNumber);
        var pageSize = Math.Clamp(request.PageSize, 1, 100);

        var (items, totalCount) = await _unitOfWork.Borrowers.GetAdminQueueAsync(
            request.KycStatus,
            request.Search,
            pageNumber,
            pageSize,
            cancellationToken);

        var dtos = items.Select(b => b.ToSummaryDto()).ToList();
        return PagedResult<BorrowerSummaryDto>.Create(dtos, pageNumber, pageSize, totalCount);
    }
}
