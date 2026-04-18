using MediatR;
using VelocityCredit.Application.Common;
using VelocityCredit.Contracts.Admin;
using VelocityCredit.Domain.Enums;

namespace VelocityCredit.Application.Admin.Queries.Reconciliation;

/// <summary>
/// Retrieves a reconciliation report by id along with paginated line items.
/// </summary>
public sealed record GetReconciliationReportDetailQuery(
    Guid ReportId,
    int ItemPage,
    int ItemPageSize,
    ReconciliationMatchStatus? MatchStatus)
    : IRequest<Result<ReconciliationReportDetailDto>>;
