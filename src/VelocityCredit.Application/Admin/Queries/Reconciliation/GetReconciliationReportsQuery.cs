using MediatR;
using VelocityCredit.Application.Common;
using VelocityCredit.Contracts.Admin;
using VelocityCredit.Contracts.Common;
using VelocityCredit.Domain.Enums;

namespace VelocityCredit.Application.Admin.Queries.Reconciliation;

/// <summary>
/// Retrieves a paged list of reconciliation report summaries filtered by status
/// and an optional date range over the reconciliation period.
/// </summary>
public sealed record GetReconciliationReportsQuery(
    int PageNumber,
    int PageSize,
    ReconciliationReportStatus? Status,
    DateOnly? From,
    DateOnly? To)
    : IRequest<Result<PagedResult<ReconciliationReportSummaryDto>>>;
