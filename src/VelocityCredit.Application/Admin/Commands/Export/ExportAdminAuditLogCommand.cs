using MediatR;
using VelocityCredit.Application.Common;
using VelocityCredit.Domain.Enums;

namespace VelocityCredit.Application.Admin.Commands.Export;

/// <summary>
/// Exports admin audit log entries matching the specified filters.
/// </summary>
public sealed record ExportAdminAuditLogCommand(
    DateOnly StartDate,
    DateOnly EndDate,
    Guid? AdminUserId,
    AdminAction? Action,
    string? TargetEntityType,
    ExportFormat Format) : IRequest<Result<byte[]>>;
