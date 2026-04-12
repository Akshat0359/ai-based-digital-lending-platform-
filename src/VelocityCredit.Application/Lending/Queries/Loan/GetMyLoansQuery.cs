using MediatR;
using VelocityCredit.Contracts.Common;
using VelocityCredit.Contracts.Lending;
using VelocityCredit.Domain.Enums;

namespace VelocityCredit.Application.Lending.Queries.Loan;

/// <summary>Returns a paged list of the current borrower's loans.</summary>
public record GetMyLoansQuery(
    LoanStatus? Status = null,
    int PageNumber = 1,
    int PageSize = 20
) : IRequest<PagedResult<LoanSummaryDto>>;
