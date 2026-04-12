using MediatR;
using VelocityCredit.Contracts.Common;
using VelocityCredit.Contracts.Lending;
using VelocityCredit.Domain.Enums;

namespace VelocityCredit.Application.Lending.Queries.LoanApplication;

/// <summary>Admin: returns the paged application review queue with filtering and sorting.</summary>
public record GetAdminApplicationQueueQuery(
    ApplicationStatus? Status = null,
    DateTime? DateFrom = null,
    DateTime? DateTo = null,
    decimal? MinAmount = null,
    decimal? MaxAmount = null,
    string? SortBy = "CreatedAt",
    bool Ascending = false,
    int PageNumber = 1,
    int PageSize = 20
) : IRequest<PagedResult<LoanApplicationSummaryDto>>;
