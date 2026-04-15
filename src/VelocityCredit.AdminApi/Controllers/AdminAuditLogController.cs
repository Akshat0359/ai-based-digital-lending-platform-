using VelocityCredit.AdminApi.Authorization;
using VelocityCredit.Contracts.Admin;
using VelocityCredit.Contracts.Common;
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
    public Task<IActionResult> GetAuditLogs(
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 20,
        [FromQuery] string? adminUserId = null,
        [FromQuery] string? action = null,
        [FromQuery] string? entityType = null,
        [FromQuery] Guid? entityId = null,
        [FromQuery] DateOnly? from = null,
        [FromQuery] DateOnly? to = null,
        [FromQuery] AuditSeverity? severity = null,
        CancellationToken cancellationToken = default)
    {
        page = Math.Max(1, page);
        pageSize = Math.Clamp(pageSize, 1, 100);

        LogGettingAuditLogs(page, pageSize, action, severity);

        // TODO: dispatch GetAdminAuditLogsQuery via MediatR when handler is implemented
        // var result = await _mediator.Send(
        //     new GetAdminAuditLogsQuery(page, pageSize, adminUserId, action,
        //         entityType, entityId, from, to, severity), cancellationToken);

        var stub = PagedResult<AdminAuditLogDto>.Create(
            [], page, pageSize, totalCount: 0);

        IActionResult ok = Ok(ApiResponse<PagedResult<AdminAuditLogDto>>.Ok(
            stub, "Audit log entries retrieved successfully"));
        return Task.FromResult(ok);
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
    public Task<IActionResult> ExportAuditLogs(
        [FromQuery] string? adminUserId = null,
        [FromQuery] string? action = null,
        [FromQuery] string? entityType = null,
        [FromQuery] Guid? entityId = null,
        [FromQuery] DateOnly? from = null,
        [FromQuery] DateOnly? to = null,
        [FromQuery] AuditSeverity? severity = null,
        [FromQuery] string format = "csv",
        CancellationToken cancellationToken = default)
    {
        if (!from.HasValue || !to.HasValue)
        {
            IActionResult bad = UnprocessableEntity(
                ApiResponse<object>.Fail("Both 'from' and 'to' dates are required for export."));
            return Task.FromResult(bad);
        }

        if (from.Value > to.Value)
        {
            IActionResult bad = UnprocessableEntity(
                ApiResponse<object>.Fail("'from' date must be on or before 'to' date."));
            return Task.FromResult(bad);
        }

        LogExportingAuditLogs(from.Value, to.Value, severity);

        // TODO: dispatch ExportAdminAuditLogsQuery via MediatR when handler is implemented
        // var csv = await _mediator.Send(
        //     new ExportAdminAuditLogsQuery(adminUserId, action, entityType,
        //         entityId, from.Value, to.Value, severity, maxRows: 100_000), cancellationToken);
        // return File(csv, "text/csv", $"audit-log-{from.Value:yyyy-MM-dd}_{to.Value:yyyy-MM-dd}.csv");

        IActionResult notImpl = StatusCode(StatusCodes.Status501NotImplemented,
            ApiResponse<object>.Fail("Audit log export handler not yet implemented."));
        return Task.FromResult(notImpl);
    }

    #region Logging

    [LoggerMessage(Level = LogLevel.Information,
        Message = "Admin listing audit logs — page {Page}, size {Size}, action {Action}, severity {Severity}")]
    private partial void LogGettingAuditLogs(int page, int size, string? action, AuditSeverity? severity);

    [LoggerMessage(Level = LogLevel.Information,
        Message = "Admin exporting audit logs from {From} to {To}, severity {Severity}")]
    private partial void LogExportingAuditLogs(DateOnly from, DateOnly to, AuditSeverity? severity);

    #endregion
}
