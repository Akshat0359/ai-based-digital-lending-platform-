using VelocityCredit.AdminApi.Authorization;
using VelocityCredit.Application.Admin.Commands.Export;
using VelocityCredit.Application.Admin.Commands.Reconciliation;
using VelocityCredit.Application.Admin.Queries.Reconciliation;
using VelocityCredit.Contracts.Admin;
using VelocityCredit.Contracts.Common;
using VelocityCredit.Domain.Enums;
using Asp.Versioning;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace VelocityCredit.AdminApi.Controllers;

/// <summary>
/// Admin endpoints for payment reconciliation against Razorpay.
/// Covers report listing, detail view, reconciliation runs,
/// item resolution, CSV export, and settlement file uploads.
/// </summary>
[ApiController]
[Route("api/v{version:apiVersion}/admin/reconciliation")]
[ApiVersion("1.0")]
[Authorize]
[Produces("application/json")]
public partial class AdminReconciliationController : ControllerBase
{
    private readonly IMediator _mediator;
    private readonly ILogger<AdminReconciliationController> _logger;

    public AdminReconciliationController(IMediator mediator, ILogger<AdminReconciliationController> logger)
    {
        _mediator = mediator;
        _logger = logger;
    }

    // ── Queries ───────────────────────────────────────────────────────────────

    /// <summary>
    /// Returns a paged list of reconciliation report summaries with optional filters.
    /// </summary>
    /// <param name="page">Page number (1-based).</param>
    /// <param name="pageSize">Number of items per page (1–100).</param>
    /// <param name="status">Optional status filter.</param>
    /// <param name="from">Optional start date filter.</param>
    /// <param name="to">Optional end date filter.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <response code="200">Paged list of reconciliation report summaries.</response>
    /// <response code="422">Invalid filter parameters.</response>
    [HttpGet("reports")]
    [Authorize(Policy = AdminPolicyNames.Reconciliation.View)]
    [ProducesResponseType(typeof(ApiResponse<PagedResult<ReconciliationReportSummaryDto>>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiResponse<object>), StatusCodes.Status422UnprocessableEntity)]
    public async Task<IActionResult> GetReports(
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 20,
        [FromQuery] ReconciliationReportStatus? status = null,
        [FromQuery] DateOnly? from = null,
        [FromQuery] DateOnly? to = null,
        CancellationToken cancellationToken = default)
    {
        page = Math.Max(1, page);
        pageSize = Math.Clamp(pageSize, 1, 100);

        if (from.HasValue && to.HasValue && from.Value > to.Value)
        {
            return UnprocessableEntity(
                ApiResponse<object>.Fail("'from' date must be on or before 'to' date."));
        }

        LogGettingReports(page, pageSize, status);

        var result = await _mediator.Send(
            new GetReconciliationReportsQuery(page, pageSize, status, from, to),
            cancellationToken);

        if (!result.IsSuccess)
        {
            return UnprocessableEntity(ApiResponse<object>.Fail(result.Error!));
        }

        return Ok(ApiResponse<PagedResult<ReconciliationReportSummaryDto>>.Ok(
            result.Value!, "Reconciliation reports retrieved successfully"));
    }

    /// <summary>
    /// Returns the full detail of a reconciliation report including paginated line items.
    /// </summary>
    /// <param name="id">Report identifier.</param>
    /// <param name="itemPage">Page number for line items (1-based).</param>
    /// <param name="itemPageSize">Page size for line items (1–100).</param>
    /// <param name="matchStatus">Optional filter on item match status.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <response code="200">Report detail with paginated items.</response>
    /// <response code="404">Report not found.</response>
    /// <response code="501">Handler not yet implemented.</response>
    [HttpGet("reports/{id:guid}")]
    [Authorize(Policy = AdminPolicyNames.Reconciliation.View)]
    [ProducesResponseType(typeof(ApiResponse<ReconciliationReportDetailDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiResponse<object>), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ApiResponse<object>), StatusCodes.Status501NotImplemented)]
    public async Task<IActionResult> GetReportDetail(
        [FromRoute] Guid id,
        [FromQuery] int itemPage = 1,
        [FromQuery] int itemPageSize = 20,
        [FromQuery] ReconciliationMatchStatus? matchStatus = null,
        CancellationToken cancellationToken = default)
    {
        LogGettingReportDetail(id);

        var result = await _mediator.Send(
            new GetReconciliationReportDetailQuery(
                id, Math.Max(1, itemPage), Math.Clamp(itemPageSize, 1, 100), matchStatus),
            cancellationToken);

        if (!result.IsSuccess)
        {
            if (result.Error!.Contains("not found", StringComparison.OrdinalIgnoreCase))
                return NotFound(ApiResponse<object>.Fail(result.Error!));

            return BadRequest(ApiResponse<object>.Fail(result.Error!));
        }

        return Ok(ApiResponse<ReconciliationReportDetailDto>.Ok(
            result.Value!, "Reconciliation report detail retrieved successfully"));
    }

    // ── Commands ──────────────────────────────────────────────────────────────

    /// <summary>
    /// Initiates a new reconciliation run for the specified date range.
    /// The run executes synchronously, so a successful response is returned
    /// only after the report has reached <c>Completed</c>.
    /// </summary>
    /// <param name="request">Reconciliation run parameters.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <response code="200">Reconciliation run completed.</response>
    /// <response code="422">Invalid period parameters.</response>
    [HttpPost("reports/run")]
    [Authorize(Policy = AdminPolicyNames.Reconciliation.Run)]
    [ProducesResponseType(typeof(ApiResponse<ReconciliationRunResultDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiResponse<object>), StatusCodes.Status422UnprocessableEntity)]
    public async Task<IActionResult> RunReconciliation(
        [FromBody] RunReconciliationRequest request,
        CancellationToken cancellationToken)
    {
        if (request.PeriodStart > request.PeriodEnd)
        {
            return UnprocessableEntity(
                ApiResponse<object>.Fail("PeriodStart must be on or before PeriodEnd."));
        }

        if (request.PeriodEnd > DateOnly.FromDateTime(DateTime.UtcNow))
        {
            return UnprocessableEntity(
                ApiResponse<object>.Fail("PeriodEnd must not be in the future."));
        }

        var daySpan = request.PeriodEnd.DayNumber - request.PeriodStart.DayNumber;
        if (daySpan > 90)
        {
            return UnprocessableEntity(
                ApiResponse<object>.Fail("Reconciliation period must not exceed 90 days."));
        }

        LogRunningReconciliation(request.PeriodStart, request.PeriodEnd);

        var result = await _mediator.Send(
            new RunReconciliationReportCommand(request.PeriodStart, request.PeriodEnd),
            cancellationToken);

        if (!result.IsSuccess)
        {
            return UnprocessableEntity(ApiResponse<object>.Fail(result.Error!));
        }

        var dto = new ReconciliationRunResultDto
        {
            ReportId = result.Value,
            // The reconciliation command is executed synchronously by the
            // handler (IReconciliationEngine.RunAsync completes before we
            // return), so the report is already in a Completed state by the
            // time we respond. Return 200 OK to match the actual lifecycle
            // rather than 202 Accepted + InProgress, which would mislead
            // clients into polling for a run that has already finished.
            Status = ReconciliationReportStatus.Completed,
            EstimatedCompletionAt = DateTime.UtcNow,
        };

        return Ok(ApiResponse<ReconciliationRunResultDto>.Ok(dto, "Reconciliation run completed"));
    }

    /// <summary>
    /// Resolves a single reconciliation line item with a given resolution.
    /// </summary>
    /// <param name="id">Reconciliation item identifier.</param>
    /// <param name="request">Resolution details.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <response code="200">Item resolved.</response>
    /// <response code="501">Handler not yet implemented.</response>
    [HttpPut("items/{id:guid}/resolve")]
    [Authorize(Policy = AdminPolicyNames.Reconciliation.Resolve)]
    [ProducesResponseType(typeof(ApiResponse<ResolveReconciliationItemResultDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiResponse<object>), StatusCodes.Status501NotImplemented)]
    public async Task<IActionResult> ResolveItem(
        [FromRoute] Guid id,
        [FromBody] ResolveReconciliationItemRequest request,
        CancellationToken cancellationToken)
    {
        LogResolvingItem(id, request.Resolution);

        var result = await _mediator.Send(
            new ResolveReconciliationItemCommand(id, request.Resolution, request.Notes),
            cancellationToken);

        if (!result.IsSuccess)
        {
            if (result.Error!.Contains("not found", StringComparison.OrdinalIgnoreCase))
                return NotFound(ApiResponse<object>.Fail(result.Error!));
            return BadRequest(ApiResponse<object>.Fail(result.Error!));
        }

        return Ok(ApiResponse<ResolveReconciliationItemResultDto>.Ok(
            result.Value!, "Item resolved successfully"));
    }

    /// <summary>
    /// Exports a reconciliation report as a CSV file download.
    /// </summary>
    /// <param name="id">Report identifier.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <response code="200">CSV file download.</response>
    /// <response code="501">Handler not yet implemented.</response>
    [HttpGet("reports/{id:guid}/export")]
    [Authorize(Policy = AdminPolicyNames.Reconciliation.View)]
    [ProducesResponseType(typeof(FileContentResult), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiResponse<object>), StatusCodes.Status501NotImplemented)]
    public async Task<IActionResult> ExportReport(
        [FromRoute] Guid id,
        CancellationToken cancellationToken)
    {
        LogExportingReport(id);

        var result = await _mediator.Send(
            new ExportReconciliationReportCommand(id, ExportFormat.CSV), cancellationToken);

        if (!result.IsSuccess)
        {
            if (result.Error!.Contains("not found", StringComparison.OrdinalIgnoreCase))
                return NotFound(ApiResponse<object>.Fail(result.Error!));
            return BadRequest(ApiResponse<object>.Fail(result.Error!));
        }

        return File(result.Value!, "text/csv", $"reconciliation-{id}.csv");
    }

    /// <summary>
    /// Uploads a settlement CSV file from the payment gateway for reconciliation.
    /// </summary>
    /// <param name="file">Settlement CSV file (max 10 MB).</param>
    /// <param name="settlementDate">Date the settlement covers.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <response code="200">Upload processed successfully.</response>
    /// <response code="400">File validation failed.</response>
    [HttpPost("reports/upload-settlement")]
    [Authorize(Policy = AdminPolicyNames.Reconciliation.Run)]
    [Consumes("multipart/form-data")]
    [ProducesResponseType(typeof(ApiResponse<SettlementUploadResultDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiResponse<object>), StatusCodes.Status400BadRequest)]
    [RequestSizeLimit(10 * 1024 * 1024)]
    public async Task<IActionResult> UploadSettlement(
        IFormFile file,
        [FromForm] DateOnly settlementDate,
        CancellationToken cancellationToken)
    {
        if (file is null || file.Length == 0)
        {
            return BadRequest(ApiResponse<object>.Fail("A non-empty file is required."));
        }

        if (!Path.GetExtension(file.FileName).Equals(".csv", StringComparison.OrdinalIgnoreCase))
        {
            return BadRequest(ApiResponse<object>.Fail("Only .csv files are accepted."));
        }

        const long maxFileSize = 10L * 1024 * 1024;
        if (file.Length > maxFileSize)
        {
            return BadRequest(ApiResponse<object>.Fail("File size must not exceed 10 MB."));
        }

        LogUploadingSettlement(settlementDate, file.Length);

        using var ms = new MemoryStream();
        await file.CopyToAsync(ms, cancellationToken);

        var result = await _mediator.Send(
            new UploadSettlementCommand(ms.ToArray(), file.FileName, settlementDate),
            cancellationToken);

        if (!result.IsSuccess)
        {
            return BadRequest(ApiResponse<object>.Fail(result.Error!));
        }

        return Ok(ApiResponse<SettlementUploadResultDto>.Ok(
            result.Value!, "Settlement file processed successfully"));
    }

    /// <summary>
    /// Returns the canonical reconciliation lane catalogue (Payments,
    /// Disbursements, Refunds) used by the admin reconciliation lane filter.
    /// Phase 03 §20.2 (A16).
    /// </summary>
    [HttpGet("lanes")]
    [Authorize(Policy = AdminPolicyNames.Reconciliation.View)]
    [ProducesResponseType(typeof(ApiResponse<List<VelocityCredit.Contracts.Payments.ReconciliationLaneDto>>), StatusCodes.Status200OK)]
    public async Task<IActionResult> ListLanes(CancellationToken cancellationToken)
    {
        var result = await _mediator.Send(
            new VelocityCredit.Application.Payments.Queries.ListReconciliationLanesQuery(),
            cancellationToken);
        if (!result.IsSuccess)
            return BadRequest(ApiResponse<object>.Fail(result.Error!));
        return Ok(ApiResponse<List<VelocityCredit.Contracts.Payments.ReconciliationLaneDto>>.Ok(
            result.Value!.ToList(), "Reconciliation lanes retrieved successfully"));
    }

    #region Logging

    [LoggerMessage(Level = LogLevel.Information,
        Message = "Admin listing reconciliation reports — page {Page}, size {Size}, status {Status}")]
    private partial void LogGettingReports(int page, int size, ReconciliationReportStatus? status);

    [LoggerMessage(Level = LogLevel.Information,
        Message = "Admin getting reconciliation report detail for {ReportId}")]
    private partial void LogGettingReportDetail(Guid reportId);

    [LoggerMessage(Level = LogLevel.Information,
        Message = "Admin running reconciliation from {Start} to {End}")]
    private partial void LogRunningReconciliation(DateOnly start, DateOnly end);

    [LoggerMessage(Level = LogLevel.Information,
        Message = "Admin resolving reconciliation item {ItemId} with resolution {Resolution}")]
    private partial void LogResolvingItem(Guid itemId, ReconciliationResolution resolution);

    [LoggerMessage(Level = LogLevel.Information,
        Message = "Admin exporting reconciliation report {ReportId}")]
    private partial void LogExportingReport(Guid reportId);

    [LoggerMessage(Level = LogLevel.Information,
        Message = "Admin uploading settlement file for {SettlementDate}, size {FileSize} bytes")]
    private partial void LogUploadingSettlement(DateOnly settlementDate, long fileSize);

    #endregion
}
