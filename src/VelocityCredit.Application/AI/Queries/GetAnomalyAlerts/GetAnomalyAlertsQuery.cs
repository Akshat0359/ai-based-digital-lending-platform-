using MediatR;
using VelocityCredit.Application.Common;
using VelocityCredit.Contracts.AI;

namespace VelocityCredit.Application.AI.Queries.GetAnomalyAlerts;

/// <summary>
/// Query to get paginated anomaly alerts for a borrower.
/// Supports filtering by status.
/// </summary>
public record GetAnomalyAlertsQuery(
    Guid BorrowerId,
    string? StatusFilter,
    int Page = 1,
    int PageSize = 20
) : IRequest<Result<List<AnomalyAlertDto>>>;
