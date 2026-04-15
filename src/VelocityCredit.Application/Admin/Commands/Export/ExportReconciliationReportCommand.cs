using MediatR;
using VelocityCredit.Application.Common;

namespace VelocityCredit.Application.Admin.Commands.Export;

/// <summary>
/// Supported file formats for admin data exports.
/// </summary>
public enum ExportFormat
{
    CSV = 0,
    Excel = 1,
}

/// <summary>
/// Exports a reconciliation report in the specified file format.
/// </summary>
public sealed record ExportReconciliationReportCommand(
    Guid ReportId,
    ExportFormat Format) : IRequest<Result<byte[]>>;
