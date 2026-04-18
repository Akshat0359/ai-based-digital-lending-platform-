using System.Globalization;
using System.Text;
using MediatR;
using Microsoft.Extensions.Logging;
using VelocityCredit.Application.Abstractions;
using VelocityCredit.Application.Common;
using VelocityCredit.Domain.Entities.Admin;

namespace VelocityCredit.Application.Admin.Commands.Export;

/// <summary>
/// Handler for <see cref="ExportReconciliationReportCommand"/>. Streams the
/// report's line items into a CSV byte buffer. Excel format is not yet
/// supported by the prototype — requests for <see cref="ExportFormat.Excel"/>
/// return a failure so callers get a clear error rather than a broken file.
/// </summary>
public sealed class ExportReconciliationReportCommandHandler
    : IRequestHandler<ExportReconciliationReportCommand, Result<byte[]>>
{
    private const int PageSize = 500;
    private const int MaxRows = 100_000;

    private static readonly string[] Header =
    [
        "ItemId",
        "PaymentId",
        "RazorpayPaymentId",
        "RazorpaySettlementId",
        "PaymentNumber",
        "MatchStatus",
        "Resolution",
        "ExpectedAmount",
        "ActualAmount",
        "Difference",
        "ResolvedBy",
        "ResolvedAt",
        "Notes",
    ];

    private readonly IUnitOfWork _unitOfWork;
    private readonly ILogger<ExportReconciliationReportCommandHandler> _logger;

    public ExportReconciliationReportCommandHandler(
        IUnitOfWork unitOfWork,
        ILogger<ExportReconciliationReportCommandHandler> logger)
    {
        _unitOfWork = unitOfWork;
        _logger = logger;
    }

    public async Task<Result<byte[]>> Handle(
        ExportReconciliationReportCommand request, CancellationToken cancellationToken)
    {
        if (request.ReportId == Guid.Empty)
        {
            return Result<byte[]>.Failure("ReportId is required.");
        }

        if (request.Format != ExportFormat.CSV)
        {
            return Result<byte[]>.Failure(
                $"Export format '{request.Format}' is not supported. Only CSV is available.");
        }

        var report = await _unitOfWork.ReconciliationReports
            .GetByIdAsync(request.ReportId, cancellationToken);
        if (report is null)
        {
            return Result<byte[]>.Failure($"Reconciliation report {request.ReportId} not found.");
        }

        using var stream = new MemoryStream();
        // BOM so Excel detects UTF-8 correctly.
        stream.Write(Encoding.UTF8.GetPreamble(), 0, Encoding.UTF8.GetPreamble().Length);

        using (var writer = new StreamWriter(stream, new UTF8Encoding(false), leaveOpen: true))
        {
            writer.NewLine = "\r\n";
            writer.WriteLine(string.Join(',', Header.Select(Quote)));

            var rowsWritten = 0;
            var page = 1;
            while (rowsWritten < MaxRows)
            {
                var (items, _) = await _unitOfWork.ReconciliationItems.GetByReportIdAsync(
                    report.Id, matchStatus: null, resolution: null, page, PageSize, cancellationToken);

                var batch = items.ToList();
                if (batch.Count == 0)
                {
                    break;
                }

                foreach (var item in batch)
                {
                    writer.WriteLine(FormatRow(item));
                    rowsWritten++;
                    if (rowsWritten >= MaxRows)
                    {
                        _logger.LogWarning(
                            "Reconciliation export truncated at {Max} rows for report {ReportId}",
                            MaxRows, report.Id);
                        break;
                    }
                }

                if (batch.Count < PageSize)
                {
                    break;
                }

                page++;
            }
        }

        _logger.LogInformation("Exported reconciliation report {ReportId} to CSV ({Bytes} bytes)",
            report.Id, stream.Length);

        return Result<byte[]>.Success(stream.ToArray());
    }

    private static string FormatRow(ReconciliationItem item)
    {
        var culture = CultureInfo.InvariantCulture;
        return string.Join(',',
        [
            Quote(item.Id.ToString()),
            Quote(item.PaymentId?.ToString() ?? string.Empty),
            Quote(item.RazorpayPaymentId ?? string.Empty),
            Quote(item.RazorpaySettlementId ?? string.Empty),
            Quote(item.PaymentNumber ?? string.Empty),
            Quote(item.MatchStatus.ToString()),
            Quote(item.Resolution.ToString()),
            Quote(item.ExpectedAmount.ToString("F2", culture)),
            Quote(item.ActualAmount.ToString("F2", culture)),
            Quote(item.Difference.ToString("F2", culture)),
            Quote(item.ResolvedBy?.ToString() ?? string.Empty),
            Quote(item.ResolvedAt?.UtcDateTime.ToString("O", culture) ?? string.Empty),
            Quote(item.ResolutionNotes ?? string.Empty),
        ]);
    }

    private static string Quote(string value)
    {
        var escaped = value.Replace("\"", "\"\"", StringComparison.Ordinal);
        return $"\"{escaped}\"";
    }
}
