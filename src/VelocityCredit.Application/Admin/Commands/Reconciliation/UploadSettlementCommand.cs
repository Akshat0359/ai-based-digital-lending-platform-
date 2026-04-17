using MediatR;
using VelocityCredit.Application.Common;
using VelocityCredit.Application.Common.Interfaces;
using VelocityCredit.Contracts.Admin;
using VelocityCredit.Domain.Enums;

namespace VelocityCredit.Application.Admin.Commands.Reconciliation;

/// <summary>
/// Uploads a Razorpay settlement CSV file for reconciliation. Parses the file,
/// validates rows, and returns a <see cref="SettlementUploadResultDto"/>.
/// The file bytes are provided as a byte array so the command remains
/// transport-agnostic (controller reads <c>IFormFile</c> into memory).
/// </summary>
public sealed record UploadSettlementCommand(
    byte[] FileContent,
    string FileName,
    DateOnly SettlementDate)
    : IRequest<Result<SettlementUploadResultDto>>, IAuditableAdminCommand
{
    /// <inheritdoc />
    public AdminAction AuditAction => AdminAction.ReconciliationReportGenerated;

    /// <inheritdoc />
    public string TargetEntityType => "SettlementUpload";

    /// <inheritdoc />
    public Guid TargetEntityId => Guid.Empty;

    /// <inheritdoc />
    public string? Reason => $"Settlement upload for {SettlementDate:yyyy-MM-dd} ({FileName})";
}
