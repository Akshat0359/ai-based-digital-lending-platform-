using System.Globalization;
using System.Text;
using MediatR;
using Microsoft.Extensions.Logging;
using VelocityCredit.Application.Abstractions;
using VelocityCredit.Application.Admin.Queries.AuditLog;
using VelocityCredit.Application.Common;
using VelocityCredit.Domain.Entities.Admin;
using VelocityCredit.Domain.Entities.Identity;

namespace VelocityCredit.Application.Admin.Commands.Export;

/// <summary>
/// Handles <see cref="ExportAdminAuditLogCommand"/>. Streams matching audit
/// entries into a CSV byte buffer (no external CSV package required).
/// The result is capped at 100,000 rows to avoid unbounded memory usage.
/// </summary>
public sealed class ExportAdminAuditLogCommandHandler
    : IRequestHandler<ExportAdminAuditLogCommand, Result<byte[]>>
{
    private const int MaxRows = 100_000;

    private readonly IUnitOfWork _unitOfWork;
    private readonly ILogger<ExportAdminAuditLogCommandHandler> _logger;

    public ExportAdminAuditLogCommandHandler(
        IUnitOfWork unitOfWork,
        ILogger<ExportAdminAuditLogCommandHandler> logger)
    {
        _unitOfWork = unitOfWork;
        _logger = logger;
    }

    public async Task<Result<byte[]>> Handle(
        ExportAdminAuditLogCommand request, CancellationToken cancellationToken)
    {
        if (request.EndDate < request.StartDate)
        {
            return Result<byte[]>.Failure("End date must be on or after start date.");
        }

        if (request.Format != ExportFormat.CSV)
        {
            return Result<byte[]>.Failure($"Export format '{request.Format}' is not supported yet.");
        }

        var from = new DateTimeOffset(request.StartDate.ToDateTime(TimeOnly.MinValue, DateTimeKind.Utc));
        var to = new DateTimeOffset(request.EndDate.ToDateTime(TimeOnly.MaxValue, DateTimeKind.Utc));

        var entries = await _unitOfWork.AdminAuditLogs.GetByDateRangeAsync(
            from, to, request.AdminUserId, request.Action, request.TargetEntityType,
            cancellationToken);

        var limited = entries.Take(MaxRows).ToList();

        // Hydrate admin usernames/emails in a single pass.
        var users = new Dictionary<Guid, ApplicationUser>();
        foreach (var id in limited.Select(e => e.AdminUserId).Distinct())
        {
            var user = await _unitOfWork.Users.GetByIdAsync(id, cancellationToken);
            if (user is not null)
            {
                users[id] = user;
            }
        }

        var bytes = WriteCsv(limited, users);
        _logger.LogInformation(
            "Exported {Count} audit entries ({Bytes} bytes)", limited.Count, bytes.Length);

        return Result<byte[]>.Success(bytes);
    }

    private static byte[] WriteCsv(
        IReadOnlyList<AdminAuditLog> entries, IReadOnlyDictionary<Guid, ApplicationUser> users)
    {
        var sb = new StringBuilder();
        sb.AppendLine(string.Join(',', new[]
        {
            "Id", "Timestamp", "AdminUserId", "AdminUserName", "AdminEmail",
            "Action", "EntityType", "EntityId", "Severity", "IpAddress",
            "UserAgent", "Reason", "Notes", "IsSuccess", "DurationMs",
        }));

        foreach (var entry in entries)
        {
            users.TryGetValue(entry.AdminUserId, out var user);

            sb.Append(Csv(entry.Id.ToString())).Append(',');
            sb.Append(Csv(entry.CreatedAtUtc.ToString("O", CultureInfo.InvariantCulture))).Append(',');
            sb.Append(Csv(entry.AdminUserId.ToString())).Append(',');
            sb.Append(Csv(string.IsNullOrWhiteSpace(entry.AdminUserName)
                ? user?.UserName ?? string.Empty
                : entry.AdminUserName)).Append(',');
            sb.Append(Csv(user?.Email ?? string.Empty)).Append(',');
            sb.Append(Csv(entry.Action.ToString())).Append(',');
            sb.Append(Csv(entry.TargetEntityType)).Append(',');
            sb.Append(Csv(entry.TargetEntityId == Guid.Empty ? "" : entry.TargetEntityId.ToString())).Append(',');
            sb.Append(Csv(GetAdminAuditLogsQueryHandler.MapSeverity(entry.Action).ToString())).Append(',');
            sb.Append(Csv(entry.IpAddress ?? string.Empty)).Append(',');
            sb.Append(Csv(entry.UserAgent ?? string.Empty)).Append(',');
            sb.Append(Csv(entry.Reason ?? string.Empty)).Append(',');
            sb.Append(Csv(entry.Notes ?? string.Empty)).Append(',');
            sb.Append(Csv(entry.IsSuccess.ToString(CultureInfo.InvariantCulture))).Append(',');
            sb.Append(Csv(entry.DurationMs?.ToString(CultureInfo.InvariantCulture) ?? string.Empty));
            sb.AppendLine();
        }

        return Encoding.UTF8.GetPreamble().Concat(Encoding.UTF8.GetBytes(sb.ToString())).ToArray();
    }

    private static string Csv(string? value)
    {
        if (string.IsNullOrEmpty(value))
        {
            return string.Empty;
        }

        var needsQuote = value.IndexOfAny(['\"', ',', '\n', '\r']) >= 0;
        var escaped = value.Replace("\"", "\"\"", StringComparison.Ordinal);
        return needsQuote ? $"\"{escaped}\"" : escaped;
    }
}
