using VelocityCredit.AdminApi.Authorization;
using VelocityCredit.Application.Admin.Commands.Export;
using VelocityCredit.Application.Admin.Queries.AuditLog;
using VelocityCredit.Contracts.Admin;
using VelocityCredit.Contracts.Common;
using VelocityCredit.Domain.Enums;
using Asp.Versioning;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace VelocityCredit.AdminApi.Controllers;

/// <summary>
/// Admin endpoints for viewing and exporting the admin audit trail.
/// All administrative actions are logged and can be queried or exported.
/// </summary>
[ApiController]
[Route("api/v{version:apiVersion}/admin/audit-log")]
[ApiVersion("1.0")]
[Authorize]
[Produces("application/json")]
public partial class AdminAuditLogController : ControllerBase
{
    private readonly IMediator _mediator;
    private readonly ILogger<AdminAuditLogController> _logger;

    public AdminAuditLogController(IMediator mediator, ILogger<AdminAuditLogController> logger)
    {
        _mediator = mediator;
        _logger = logger;
    }

    // ── Queries ───────────────────────────────────────────────────────────────

    /// <summary>
    /// Returns a paged list of admin audit log entries with optional filters.
    /// </summary>
    /// <param name="page">Page number (1-based).</param>
    /// <param name="pageSize">Number of items per page (1–100).</param>
    /// <param name="adminUserId">Optional filter by admin user identifier.</param>
    /// <param name="action">Optional filter by action name (e.g., "ApplicationApproved").</param>
    /// <param name="entityType">Optional filter by entity type (e.g., "LoanApplication").</param>
    /// <param name="entityId">Optional filter by entity identifier.</param>
    /// <param name="from">Optional start date filter.</param>
    /// <param name="to">Optional end date filter.</param>
    /// <param name="severity">Optional severity filter.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <response code="200">Paged list of audit log entries.</response>
    [HttpGet]
    [Authorize(Policy = AdminPolicyNames.AuditLog.View)]
    [ProducesResponseType(typeof(ApiResponse<PagedResult<AdminAuditLogDto>>), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetAuditLogs(
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 20,
        [FromQuery] Guid? adminUserId = null,
        [FromQuery] string? action = null,
        [FromQuery] string? entityType = null,
        [FromQuery] Guid? entityId = null,
        [FromQuery] DateTime? from = null,
        [FromQuery] DateTime? to = null,
        [FromQuery] AuditSeverity? severity = null,
        CancellationToken cancellationToken = default)
    {
        page = Math.Max(1, page);
        pageSize = Math.Clamp(pageSize, 1, 100);

        LogGettingAuditLogs(page, pageSize, action, severity);

        var result = await _mediator.Send(
            new GetAdminAuditLogsQuery(page, pageSize, adminUserId, action,
                entityType, entityId, from, to, severity),
            cancellationToken);

        return Ok(ApiResponse<PagedResult<AdminAuditLogDto>>.Ok(
            result, "Audit log entries retrieved successfully"));
    }

    /// <summary>
    /// Exports audit log entries matching the given filters as a CSV file.
    /// A date range is required and the result is capped at 100,000 rows.
    /// </summary>
    /// <param name="adminUserId">Optional filter by admin user identifier.</param>
    /// <param name="action">Optional filter by action name.</param>
    /// <param name="entityType">Optional filter by entity type.</param>
    /// <param name="entityId">Optional filter by entity identifier.</param>
    /// <param name="from">Start date (required).</param>
    /// <param name="to">End date (required).</param>
    /// <param name="severity">Optional severity filter.</param>
    /// <param name="format">Export format (only "csv" is supported).</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <response code="200">CSV file download.</response>
    /// <response code="422">Missing or invalid date range.</response>
    /// <response code="501">Handler not yet implemented.</response>
    [HttpGet("export")]
    [Authorize(Policy = AdminPolicyNames.AuditLog.Export)]
    [ProducesResponseType(typeof(FileContentResult), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiResponse<object>), StatusCodes.Status422UnprocessableEntity)]
    [ProducesResponseType(typeof(ApiResponse<object>), StatusCodes.Status501NotImplemented)]
    public async Task<IActionResult> ExportAuditLogs(
        [FromQuery] Guid? adminUserId = null,
        [FromQuery] string? action = null,
        [FromQuery] string? entityType = null,
        [FromQuery] Guid? entityId = null,
        [FromQuery] DateTime? from = null,
        [FromQuery] DateTime? to = null,
        [FromQuery] AuditSeverity? severity = null,
        [FromQuery] string format = "csv",
        CancellationToken cancellationToken = default)
    {
        if (!from.HasValue || !to.HasValue)
        {
            return UnprocessableEntity(
                ApiResponse<object>.Fail("Both 'from' and 'to' dates are required for export."));
        }

        if (from.Value > to.Value)
        {
            return UnprocessableEntity(
                ApiResponse<object>.Fail("'from' date must be on or before 'to' date."));
        }

        if (!string.Equals(format, "csv", StringComparison.OrdinalIgnoreCase))
        {
            return UnprocessableEntity(
                ApiResponse<object>.Fail($"Export format '{format}' is not supported. Only 'csv' is supported."));
        }

        LogExportingAuditLogs(from.Value, to.Value, severity);

        AdminAction? actionFilter = null;
        if (!string.IsNullOrWhiteSpace(action)
            && Enum.TryParse<AdminAction>(action, ignoreCase: true, out var parsedAction))
        {
            actionFilter = parsedAction;
        }

        var command = new ExportAdminAuditLogCommand(
            StartDate: DateOnly.FromDateTime(from.Value),
            EndDate: DateOnly.FromDateTime(to.Value),
            AdminUserId: adminUserId,
            Action: actionFilter,
            TargetEntityType: entityType,
            Format: ExportFormat.CSV);

        var result = await _mediator.Send(command, cancellationToken);
        if (result.IsFailure)
        {
            return UnprocessableEntity(ApiResponse<object>.Fail(result.Error ?? "Export failed."));
        }

        var fileName = $"audit-log-{from.Value:yyyy-MM-dd}_{to.Value:yyyy-MM-dd}.csv";
        return File(result.Value!, "text/csv", fileName);
    }

    #region Logging

    [LoggerMessage(Level = LogLevel.Information,
        Message = "Admin listing audit logs — page {Page}, size {Size}, action {Action}, severity {Severity}")]
    private partial void LogGettingAuditLogs(int page, int size, string? action, AuditSeverity? severity);

    [LoggerMessage(Level = LogLevel.Information,
        Message = "Admin exporting audit logs from {From} to {To}, severity {Severity}")]
    private partial void LogExportingAuditLogs(DateTime from, DateTime to, AuditSeverity? severity);

    #endregion
}
