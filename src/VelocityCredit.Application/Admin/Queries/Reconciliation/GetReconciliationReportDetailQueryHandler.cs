using MediatR;
using Microsoft.Extensions.Logging;
using VelocityCredit.Application.Abstractions;
using VelocityCredit.Application.Common;
using VelocityCredit.Contracts.Admin;
using VelocityCredit.Contracts.Common;
using VelocityCredit.Domain.Entities.Admin;

namespace VelocityCredit.Application.Admin.Queries.Reconciliation;

/// <summary>
/// Handler for <see cref="GetReconciliationReportDetailQuery"/>. Loads the
/// parent report then pages through its line items (filtered by match status)
/// via the item repository.
/// </summary>
public sealed class GetReconciliationReportDetailQueryHandler
    : IRequestHandler<GetReconciliationReportDetailQuery, Result<ReconciliationReportDetailDto>>
{
    private readonly IUnitOfWork _unitOfWork;
    private readonly ILogger<GetReconciliationReportDetailQueryHandler> _logger;

    public GetReconciliationReportDetailQueryHandler(
        IUnitOfWork unitOfWork,
        ILogger<GetReconciliationReportDetailQueryHandler> logger)
    {
        _unitOfWork = unitOfWork;
        _logger = logger;
    }

    public async Task<Result<ReconciliationReportDetailDto>> Handle(
        GetReconciliationReportDetailQuery request, CancellationToken cancellationToken)
    {
        if (request.ReportId == Guid.Empty)
        {
            return Result<ReconciliationReportDetailDto>.Failure("ReportId is required.");
        }

        var report = await _unitOfWork.ReconciliationReports
            .GetByIdAsync(request.ReportId, cancellationToken);
        if (report is null)
        {
            return Result<ReconciliationReportDetailDto>.Failure(
                $"Reconciliation report {request.ReportId} not found.");
        }

        var page = Math.Max(1, request.ItemPage);
        var size = Math.Clamp(request.ItemPageSize, 1, 100);

        var (items, total) = await _unitOfWork.ReconciliationItems.GetByReportIdAsync(
            report.Id, request.MatchStatus, resolution: null, page, size, cancellationToken);

        var itemDtos = items.Select(MapItem).ToList();
        var paged = PagedResult<ReconciliationItemDto>.Create(itemDtos, page, size, total);

        var totalPayments = report.TotalRazorpayPayments + report.MissingInRazorpayCount;
        decimal matchRate = totalPayments == 0
            ? 0m
            : Math.Round((decimal)report.MatchedCount * 100m / totalPayments, 2);

        var detail = new ReconciliationReportDetailDto
        {
            Id = report.Id,
            PeriodStart = report.PeriodStart,
            PeriodEnd = report.PeriodEnd,
            Status = report.Status,
            InitiatedBy = report.GeneratedBy.ToString(),
            CreatedAt = report.CreatedAtUtc,
            CompletedAt = report.CompletedAt?.UtcDateTime,
            TotalPayments = totalPayments,
            MatchedCount = report.MatchedCount,
            UnmatchedCount = report.UnmatchedInRazorpayCount,
            MissingCount = report.MissingInRazorpayCount,
            MismatchedCount = report.AmountMismatchCount,
            TotalAmountProcessed = report.TotalRazorpayAmount + report.MissingInRazorpayAmount,
            TotalAmountMismatched = report.UnmatchedInRazorpayAmount + report.MissingInRazorpayAmount,
            MatchRate = matchRate,
            Items = paged,
        };

        _logger.LogDebug(
            "Returned reconciliation report {ReportId} with {Count}/{Total} items",
            report.Id, itemDtos.Count, total);

        return Result<ReconciliationReportDetailDto>.Success(detail);
    }

    private static ReconciliationItemDto MapItem(ReconciliationItem item) => new()
    {
        Id = item.Id,
        PaymentId = item.PaymentId,
        RazorpayPaymentId = item.RazorpayPaymentId,
        RazorpayOrderId = null,
        MatchStatus = item.MatchStatus,
        InternalAmount = item.ExpectedAmount,
        RazorpayAmount = item.ActualAmount,
        AmountDifference = Math.Abs(item.Difference),
        MismatchReason = item.MatchStatus.ToString(),
        Resolution = item.Resolution,
        ResolvedBy = item.ResolvedBy?.ToString(),
        ResolvedAt = item.ResolvedAt?.UtcDateTime,
        ResolutionNotes = item.ResolutionNotes,
    };
}
