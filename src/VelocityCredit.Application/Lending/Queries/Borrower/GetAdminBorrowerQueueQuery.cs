using MediatR;
using VelocityCredit.Contracts.Common;
using VelocityCredit.Contracts.Lending;
using VelocityCredit.Domain.Enums;

namespace VelocityCredit.Application.Lending.Queries.Borrower;

/// <summary>
/// Admin: paged list of borrowers with optional KYC-status filter and free-text search.
/// Used by the admin KYC verification queue.
/// </summary>
public record GetAdminBorrowerQueueQuery(
    KycStatus? KycStatus = null,
    string? Search = null,
    int PageNumber = 1,
    int PageSize = 20
) : IRequest<PagedResult<BorrowerSummaryDto>>;
