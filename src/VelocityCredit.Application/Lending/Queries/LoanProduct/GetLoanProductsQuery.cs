using MediatR;
using VelocityCredit.Contracts.Common;
using VelocityCredit.Contracts.Lending;
using VelocityCredit.Domain.Enums;

namespace VelocityCredit.Application.Lending.Queries.LoanProduct;

/// <summary>Returns a paged list of loan products. Active-only by default.</summary>
public record GetLoanProductsQuery(
    int PageNumber = 1,
    int PageSize = 20,
    LoanProductType? Type = null,
    bool ActiveOnly = true
) : IRequest<PagedResult<LoanProductDto>>;
