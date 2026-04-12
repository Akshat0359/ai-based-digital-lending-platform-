using MediatR;
using Microsoft.Extensions.Logging;
using VelocityCredit.Application.Abstractions;
using VelocityCredit.Application.Common;
using VelocityCredit.Contracts.Common;
using VelocityCredit.Contracts.Lending;

namespace VelocityCredit.Application.Lending.Queries.LoanProduct;

/// <summary>Retrieves a paged list of loan products.</summary>
public class GetLoanProductsQueryHandler
    : BaseCommandHandler, IRequestHandler<GetLoanProductsQuery, PagedResult<LoanProductDto>>
{
    private readonly IUnitOfWork _unitOfWork;

    public GetLoanProductsQueryHandler(
        IUnitOfWork unitOfWork,
        ICurrentUser currentUser,
        ILogger<GetLoanProductsQueryHandler> logger)
        : base(currentUser, logger)
    {
        _unitOfWork = unitOfWork;
    }

    public async Task<PagedResult<LoanProductDto>> Handle(
        GetLoanProductsQuery request,
        CancellationToken cancellationToken)
    {
        var (items, totalCount) = await _unitOfWork.LoanProducts.GetPagedAsync(
            request.PageNumber,
            request.PageSize,
            request.Type,
            request.ActiveOnly,
            cancellationToken);

        var dtos = items.Select(p => p.ToDto()).ToList();
        return PagedResult<LoanProductDto>.Create(dtos, request.PageNumber, request.PageSize, totalCount);
    }
}
