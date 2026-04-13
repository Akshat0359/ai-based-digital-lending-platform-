using VelocityCredit.Api.Authorization;
using VelocityCredit.Application.Analytics.Commands;
using VelocityCredit.Application.Analytics.Queries;
using VelocityCredit.Application.Common;
using VelocityCredit.Contracts.Analytics;
using VelocityCredit.Contracts.Common;
using VelocityCredit.Domain.Enums;
using Asp.Versioning;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace VelocityCredit.Api.Controllers;

/// <summary>
/// Bank statement analytics endpoints.
/// Upload statements, browse parsed transactions, and retrieve financial analyses.
/// All endpoints require authentication; ownership is enforced in the CQRS handlers.
/// </summary>
[ApiController]
[Route("api/v{version:apiVersion}/analytics")]
[ApiVersion("1.0")]
[Authorize(Policy = PolicyNames.Analytics.ManageOwn)]
[Produces("application/json")]
public partial class AnalyticsController : ControllerBase
{
    private const long MaxFileSizeBytes = 10 * 1024 * 1024; // 10 MB

    private readonly IMediator _mediator;
    private readonly ILogger<AnalyticsController> _logger;

    public AnalyticsController(IMediator mediator, ILogger<AnalyticsController> logger)
    {
        _mediator = mediator;
        _logger = logger;
    }

    // ──────────────────────────────────────────────────────────────────
    //  Upload
    // ──────────────────────────────────────────────────────────────────

    /// <summary>
    /// Uploads a bank statement file for parsing and analysis.
    /// Accepts multipart/form-data with the statement file and an optional bank name hint.
    /// </summary>
    /// <param name="file">The bank statement file to upload.</param>
    /// <param name="bankName">Optional bank name hint to improve parsing accuracy.</param>
    /// <response code="201">Statement uploaded and queued for parsing.</response>
    /// <response code="400">Validation error or missing file.</response>
    /// <response code="413">File exceeds the 10 MB limit.</response>
    [HttpPost("upload")]
    [Consumes("multipart/form-data")]
    [ProducesResponseType(typeof(ApiResponse<TransactionLogSummaryDto>), StatusCodes.Status201Created)]
    [ProducesResponseType(typeof(ApiResponse<object>), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ApiResponse<object>), StatusCodes.Status413PayloadTooLarge)]
    public async Task<IActionResult> Upload(
        [FromForm] IFormFile file,
        [FromForm] string? bankName = null,
        CancellationToken cancellationToken = default)
    {
        if (file is null || file.Length == 0)
            return BadRequest(ApiResponse<object>.Fail("No file was provided"));

        if (file.Length > MaxFileSizeBytes)
            return StatusCode(StatusCodes.Status413PayloadTooLarge,
                ApiResponse<object>.Fail("File size must not exceed 10 MB"));

        LogUploadingStatement(file.FileName, file.Length, bankName);

        var command = new UploadTransactionLogCommand(
            file.FileName,
            file.Length,
            file.ContentType,
            file.OpenReadStream(),
            bankName);

        var result = await _mediator.Send(command, cancellationToken);
        if (result.IsFailure)
            return BadRequest(ApiResponse<object>.Fail(result.Error!));

        LogStatementUploaded(result.Value!.Id);
        return StatusCode(StatusCodes.Status201Created,
            ApiResponse<TransactionLogSummaryDto>.Ok(result.Value!, "Statement uploaded successfully"));
    }

    // ──────────────────────────────────────────────────────────────────
    //  Transaction Logs
    // ──────────────────────────────────────────────────────────────────

    /// <summary>
    /// Returns a paged list of the current user's uploaded transaction logs.
    /// </summary>
    /// <param name="page">Page number (1-based, default 1).</param>
    /// <param name="pageSize">Page size (default 20, max 100).</param>
    /// <response code="200">Paged list of transaction log summaries.</response>
    [HttpGet("logs")]
    [ProducesResponseType(typeof(ApiResponse<PagedTransactionLogResult>), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetLogs(
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 20,
        CancellationToken cancellationToken = default)
    {
        page = Math.Max(1, page);
        pageSize = Math.Clamp(pageSize, 1, 100);

        LogGettingLogs(page, pageSize);

        var query = new GetTransactionLogsQuery(page, pageSize);
        var result = await _mediator.Send(query, cancellationToken);

        return ToActionResult(result, "Transaction logs retrieved");
    }

    // ──────────────────────────────────────────────────────────────────
    //  Transaction Records
    // ──────────────────────────────────────────────────────────────────

    /// <summary>
    /// Returns parsed transactions for a given transaction log, with optional filters.
    /// </summary>
    /// <param name="logId">Transaction log ID.</param>
    /// <param name="category">Optional category filter.</param>
    /// <param name="type">Optional transaction type filter (Credit / Debit).</param>
    /// <param name="dateFrom">Optional start date filter (inclusive).</param>
    /// <param name="dateTo">Optional end date filter (inclusive).</param>
    /// <param name="page">Page number (1-based, default 1).</param>
    /// <param name="pageSize">Page size (default 20, max 100).</param>
    /// <response code="200">Paged list of transaction records.</response>
    /// <response code="404">Transaction log not found or access denied.</response>
    [HttpGet("logs/{logId:guid}/transactions")]
    [ProducesResponseType(typeof(ApiResponse<PagedTransactionRecordResult>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiResponse<object>), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetTransactions(
        Guid logId,
        [FromQuery] string? category = null,
        [FromQuery] TransactionType? type = null,
        [FromQuery] DateOnly? dateFrom = null,
        [FromQuery] DateOnly? dateTo = null,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 20,
        CancellationToken cancellationToken = default)
    {
        page = Math.Max(1, page);
        pageSize = Math.Clamp(pageSize, 1, 100);

        LogGettingTransactions(logId, category, type);

        var query = new GetTransactionRecordsQuery(logId, category, dateFrom, dateTo, type, page, pageSize);
        var result = await _mediator.Send(query, cancellationToken);

        return ToActionResult(result, "Transactions retrieved");
    }

    // ──────────────────────────────────────────────────────────────────
    //  Financial Statement
    // ──────────────────────────────────────────────────────────────────

    /// <summary>
    /// Returns the full financial statement generated from a transaction log.
    /// </summary>
    /// <param name="logId">Transaction log ID.</param>
    /// <response code="200">Financial statement data.</response>
    /// <response code="404">Transaction log or statement not found.</response>
    [HttpGet("logs/{logId:guid}/statement")]
    [ProducesResponseType(typeof(ApiResponse<FinancialStatementDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiResponse<object>), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetStatement(Guid logId, CancellationToken cancellationToken)
    {
        LogGettingStatement(logId);

        var result = await _mediator.Send(new GetFinancialStatementQuery(logId), cancellationToken);

        return ToActionResult(result, "Financial statement retrieved");
    }

    // ──────────────────────────────────────────────────────────────────
    //  Analysis Endpoints
    // ──────────────────────────────────────────────────────────────────

    /// <summary>
    /// Returns income analysis derived from a transaction log's financial statement.
    /// </summary>
    /// <param name="logId">Transaction log ID.</param>
    /// <response code="200">Income analysis data.</response>
    /// <response code="404">Transaction log or statement not found.</response>
    [HttpGet("logs/{logId:guid}/income")]
    [ProducesResponseType(typeof(ApiResponse<IncomeAnalysisDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiResponse<object>), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetIncomeAnalysis(Guid logId, CancellationToken cancellationToken)
    {
        LogGettingAnalysis(logId, "income");

        var result = await _mediator.Send(new GetIncomeAnalysisQuery(logId), cancellationToken);

        return ToActionResult(result, "Income analysis retrieved");
    }

    /// <summary>
    /// Returns expense analysis derived from a transaction log's financial statement.
    /// </summary>
    /// <param name="logId">Transaction log ID.</param>
    /// <response code="200">Expense analysis data.</response>
    /// <response code="404">Transaction log or statement not found.</response>
    [HttpGet("logs/{logId:guid}/expenses")]
    [ProducesResponseType(typeof(ApiResponse<ExpenseAnalysisDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiResponse<object>), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetExpenseAnalysis(Guid logId, CancellationToken cancellationToken)
    {
        LogGettingAnalysis(logId, "expense");

        var result = await _mediator.Send(new GetExpenseAnalysisQuery(logId), cancellationToken);

        return ToActionResult(result, "Expense analysis retrieved");
    }

    /// <summary>
    /// Returns savings analysis derived from a transaction log's financial statement.
    /// </summary>
    /// <param name="logId">Transaction log ID.</param>
    /// <response code="200">Savings analysis data.</response>
    /// <response code="404">Transaction log or statement not found.</response>
    [HttpGet("logs/{logId:guid}/savings")]
    [ProducesResponseType(typeof(ApiResponse<SavingsAnalysisDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiResponse<object>), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetSavingsAnalysis(Guid logId, CancellationToken cancellationToken)
    {
        LogGettingAnalysis(logId, "savings");

        var result = await _mediator.Send(new GetSavingsAnalysisQuery(logId), cancellationToken);

        return ToActionResult(result, "Savings analysis retrieved");
    }

    // ──────────────────────────────────────────────────────────────────
    //  Category Override
    // ──────────────────────────────────────────────────────────────────

    /// <summary>
    /// Overrides the auto-categorised category of a transaction record.
    /// </summary>
    /// <param name="id">Transaction record ID.</param>
    /// <param name="request">New category values.</param>
    /// <response code="200">Updated transaction record.</response>
    /// <response code="400">Validation failure.</response>
    /// <response code="404">Transaction record not found or access denied.</response>
    [HttpPut("transactions/{id:guid}/category")]
    [ProducesResponseType(typeof(ApiResponse<TransactionRecordDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiResponse<object>), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ApiResponse<object>), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> OverrideCategory(
        Guid id,
        [FromBody] OverrideCategoryRequest request,
        CancellationToken cancellationToken)
    {
        LogOverridingCategory(id, request.Category);

        var command = new OverrideCategoryCommand(id, request.Category, request.SubCategory);
        var result = await _mediator.Send(command, cancellationToken);

        return ToActionResult(result, "Category updated");
    }

    #region Helpers

    private IActionResult ToActionResult<T>(Result<T> result, string successMessage)
    {
        if (result.IsSuccess)
            return Ok(ApiResponse<T>.Ok(result.Value!, successMessage));

        if (result.Error!.Contains("not found", StringComparison.OrdinalIgnoreCase))
            return NotFound(ApiResponse<object>.Fail(result.Error!));

        return BadRequest(ApiResponse<object>.Fail(result.Error!));
    }

    #endregion

    #region Logging

    [LoggerMessage(Level = LogLevel.Information,
        Message = "Uploading bank statement '{FileName}' ({Size} bytes), bank hint: {BankName}")]
    private partial void LogUploadingStatement(string fileName, long size, string? bankName);

    [LoggerMessage(Level = LogLevel.Information,
        Message = "Statement uploaded with log ID {LogId}")]
    private partial void LogStatementUploaded(Guid logId);

    [LoggerMessage(Level = LogLevel.Information,
        Message = "Getting transaction logs page {Page}, size {PageSize}")]
    private partial void LogGettingLogs(int page, int pageSize);

    [LoggerMessage(Level = LogLevel.Information,
        Message = "Getting transactions for log {LogId}, category {Category}, type {Type}")]
    private partial void LogGettingTransactions(Guid logId, string? category, TransactionType? type);

    [LoggerMessage(Level = LogLevel.Information,
        Message = "Getting financial statement for log {LogId}")]
    private partial void LogGettingStatement(Guid logId);

    [LoggerMessage(Level = LogLevel.Information,
        Message = "Getting {AnalysisType} analysis for log {LogId}")]
    private partial void LogGettingAnalysis(Guid logId, string analysisType);

    [LoggerMessage(Level = LogLevel.Information,
        Message = "Overriding category for transaction {TransactionId} to '{NewCategory}'")]
    private partial void LogOverridingCategory(Guid transactionId, string newCategory);

    #endregion
}
