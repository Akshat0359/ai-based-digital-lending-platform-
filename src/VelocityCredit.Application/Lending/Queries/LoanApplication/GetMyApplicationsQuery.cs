using MediatR;
using VelocityCredit.Contracts.Common;
using VelocityCredit.Contracts.Lending;
using VelocityCredit.Domain.Enums;

namespace VelocityCredit.Application.Lending.Queries.LoanApplication;

/// <summary>Returns a paged list of the current borrower's loan applications.</summary>
public record GetMyApplicationsQuery(
    ApplicationStatus? Status = null,
    int PageNumber = 1,
    int PageSize = 20
) : IRequest<PagedResult<LoanApplicationSummaryDto>>;
