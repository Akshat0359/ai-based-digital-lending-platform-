using MediatR;
using Microsoft.Extensions.Logging;
using VelocityCredit.Application.Abstractions;
using VelocityCredit.Application.Common;
using VelocityCredit.Contracts.Admin;
using VelocityCredit.Contracts.Common;
using VelocityCredit.Domain.Entities.Admin;

namespace VelocityCredit.Application.Admin.Queries.Reconciliation;

/// <summary>
/// Handler for <see cref="GetReconciliationReportsQuery"/>. Returns paged
/// <see cref="ReconciliationReportSummaryDto"/>s.
/// </summary>
public sealed class GetReconciliationReportsQueryHandler
    : IRequestHandler<GetReconciliationReportsQuery,
        Result<PagedResult<ReconciliationReportSummaryDto>>>
{
    private readonly IUnitOfWork _unitOfWork;
    private readonly ILogger<GetReconciliationReportsQueryHandler> _logger;

    public GetReconciliationReportsQueryHandler(
        IUnitOfWork unitOfWork,
        ILogger<GetReconciliationReportsQueryHandler> logger)
    {
        _unitOfWork = unitOfWork;
        _logger = logger;
    }

    public async Task<Result<PagedResult<ReconciliationReportSummaryDto>>> Handle(
        GetReconciliationReportsQuery request, CancellationToken cancellationToken)
    {
        if (request.From.HasValue && request.To.HasValue && request.From > request.To)
        {
            return Result<PagedResult<ReconciliationReportSummaryDto>>.Failure(
                "'From' date must be on or before 'To' date.");
        }

        var page = Math.Max(1, request.PageNumber);
        var size = Math.Clamp(request.PageSize, 1, 100);

        var (items, total) = await _unitOfWork.ReconciliationReports.GetPagedAsync(
            request.Status, request.From, request.To, page, size, cancellationToken);

        var summaries = items.Select(Map).ToList();
        var paged = PagedResult<ReconciliationReportSummaryDto>.Create(summaries, page, size, total);

        _logger.LogDebug(
            "Returned {Count} reconciliation reports (total {Total}, page {Page}/{Size})",
            summaries.Count, total, page, size);

        return Result<PagedResult<ReconciliationReportSummaryDto>>.Success(paged);
    }

    private static ReconciliationReportSummaryDto Map(ReconciliationReport r)
    {
        var total = r.TotalRazorpayPayments + r.MissingInRazorpayCount;
        decimal matchRate = total == 0
            ? 0m
            : Math.Round((decimal)r.MatchedCount * 100m / total, 2);

        return new ReconciliationReportSummaryDto
        {
            Id = r.Id,
            PeriodStart = r.PeriodStart,
            PeriodEnd = r.PeriodEnd,
            Status = r.Status,
            TotalPayments = total,
            MatchedCount = r.MatchedCount,
            UnmatchedCount = r.UnmatchedInRazorpayCount,
            MissingCount = r.MissingInRazorpayCount,
            MismatchedCount = r.AmountMismatchCount,
            MatchRate = matchRate,
            InitiatedBy = r.GeneratedBy.ToString(),
            CreatedAt = r.CreatedAtUtc,
            CompletedAt = r.CompletedAt?.UtcDateTime,
        };
    }
}
