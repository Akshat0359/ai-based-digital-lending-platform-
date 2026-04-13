using VelocityCredit.AdminApi.Authorization;
using VelocityCredit.Application.Analytics.Queries;
using VelocityCredit.Application.Common;
using VelocityCredit.Contracts.Analytics;
using VelocityCredit.Contracts.Common;
using Asp.Versioning;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace VelocityCredit.AdminApi.Controllers;

/// <summary>
/// Admin endpoints for viewing borrower financial analytics and statements.
/// Provides read-only access to transaction logs and generated financial statements.
/// Per-method authorization controls access to individual operations.
/// </summary>
[ApiController]
[Route("api/v{version:apiVersion}/admin")]
[ApiVersion("1.0")]
[Produces("application/json")]
public partial class AdminAnalyticsController : ControllerBase
{
    private readonly IMediator _mediator;
    private readonly ILogger<AdminAnalyticsController> _logger;

    public AdminAnalyticsController(IMediator mediator, ILogger<AdminAnalyticsController> logger)
    {
        _mediator = mediator;
        _logger = logger;
    }

    // ── Queries ───────────────────────────────────────────────────────────────

    /// <summary>
    /// Returns a paged list of transaction logs (financial statements) for a borrower.
    /// Requires: Administrator or Manager role.
    /// </summary>
    /// <param name="borrowerId">Borrower ID to look up.</param>
    /// <param name="pageNumber">Page number (1-based).</param>
    /// <param name="pageSize">Page size (max 100).</param>
    /// <response code="200">Paged list of transaction log summaries.</response>
    /// <response code="404">Borrower not found.</response>
    [HttpGet("borrowers/{borrowerId:guid}/financial-statements")]
    [Authorize(Policy = AdminPolicyNames.Analytics.View)]
    [ProducesResponseType(typeof(ApiResponse<PagedResult<TransactionLogSummaryDto>>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiResponse<object>), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetBorrowerFinancialStatements(
        Guid borrowerId,
        [FromQuery] int pageNumber = 1,
        [FromQuery] int pageSize = 20,
        CancellationToken cancellationToken = default)
    {
        pageNumber = Math.Max(1, pageNumber);
        pageSize = Math.Clamp(pageSize, 1, 100);

        LogGettingBorrowerStatements(borrowerId, pageNumber, pageSize);

        var result = await _mediator.Send(
            new GetBorrowerTransactionLogsQuery(borrowerId, pageNumber, pageSize), cancellationToken);

        if (result.IsFailure)
        {
            if (result.Error!.Contains("not found", StringComparison.OrdinalIgnoreCase))
                return NotFound(ApiResponse<object>.Fail(result.Error!));
            return BadRequest(ApiResponse<object>.Fail(result.Error!));
        }

        var paged = PagedResult<TransactionLogSummaryDto>.Create(
            result.Value!.Items, result.Value.PageNumber,
            result.Value.PageSize, result.Value.TotalCount);

        return Ok(ApiResponse<PagedResult<TransactionLogSummaryDto>>.Ok(
            paged, "Financial statements retrieved successfully"));
    }

    /// <summary>
    /// Returns the full financial statement for a specific transaction log.
    /// Requires: Administrator or Manager role.
    /// </summary>
    /// <param name="logId">Transaction log ID.</param>
    /// <response code="200">Financial statement.</response>
    /// <response code="404">Transaction log not found or statement not generated.</response>
    [HttpGet("analytics/logs/{logId:guid}/statement")]
    [Authorize(Policy = AdminPolicyNames.Analytics.View)]
    [ProducesResponseType(typeof(ApiResponse<FinancialStatementDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiResponse<object>), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetFinancialStatement(
        Guid logId,
        CancellationToken cancellationToken)
    {
        LogGettingFinancialStatement(logId);

        var result = await _mediator.Send(
            new GetFinancialStatementQuery(logId), cancellationToken);
        if (!result.IsSuccess)
        {
            if (result.Error!.Contains("not found", StringComparison.OrdinalIgnoreCase))
                return NotFound(ApiResponse<object>.Fail(result.Error!));

            return BadRequest(ApiResponse<object>.Fail(result.Error!));
        }

        return Ok(ApiResponse<FinancialStatementDto>.Ok(
            result.Value!, "Financial statement retrieved successfully"));
    }

    #region Logging

    [LoggerMessage(Level = LogLevel.Information,
        Message = "Admin getting financial statements for borrower {BorrowerId} — page {Page}, size {Size}")]
    private partial void LogGettingBorrowerStatements(Guid borrowerId, int page, int size);

    [LoggerMessage(Level = LogLevel.Information,
        Message = "Admin getting financial statement for log {LogId}")]
    private partial void LogGettingFinancialStatement(Guid logId);

    #endregion
}
