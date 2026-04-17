using VelocityCredit.Api.Authorization;
using VelocityCredit.Application.AI.Commands.DismissAnomalyAlert;
using VelocityCredit.Application.AI.Queries.GetAnomalyAlerts;
using VelocityCredit.Application.AI.Queries.GetCreditAssessment;
using VelocityCredit.Application.AI.Queries.GetCreditScore;
using VelocityCredit.Application.AI.Queries.GetFinancialHealth;
using VelocityCredit.Application.AI.Queries.GetLoanRecommendations;
using VelocityCredit.Contracts.AI;
using VelocityCredit.Contracts.Common;
using Asp.Versioning;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace VelocityCredit.Api.Controllers;

/// <summary>
/// AI-powered credit assessment, loan recommendations, anomaly detection,
/// and financial health endpoints for authenticated borrowers.
/// </summary>
[ApiController]
[Route("api/v{version:apiVersion}/ai")]
[ApiVersion("1.0")]
[Produces("application/json")]
public partial class AiController : ControllerBase
{
    private readonly IMediator _mediator;
    private readonly ILogger<AiController> _logger;

    public AiController(IMediator mediator, ILogger<AiController> logger)
    {
        _mediator = mediator;
        _logger = logger;
    }

    // ── Credit Scoring ────────────────────────────────────────────────────────

    /// <summary>
    /// Get an AI credit score for a loan application.
    /// </summary>
    /// <response code="200">Credit score assessment.</response>
    /// <response code="400">Validation or business rule error.</response>
    [HttpPost("credit-score")]
    [Authorize(Policy = PolicyNames.AI.CreditScore)]
    [ProducesResponseType(typeof(ApiResponse<CreditScoreResponseDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiResponse<object>), StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> GetCreditScore(
        [FromBody] GetCreditScoreRequest request,
        CancellationToken cancellationToken)
    {
        LogRequestingCreditScore(request.BorrowerId);
        var query = new GetCreditScoreQuery(
            request.BorrowerId, request.LoanProductId, request.LoanApplicationId,
            request.LoanAmount, request.TenureMonths, request.ProposedEmi);

        var result = await _mediator.Send(query, cancellationToken);
        if (result.IsFailure)
            return BadRequest(ApiResponse<object>.Fail(result.Error!));

        return Ok(ApiResponse<CreditScoreResponseDto>.Ok(
            result.Value!, "Credit score assessed successfully"));
    }

    /// <summary>
    /// Get the latest credit assessment for a borrower.
    /// </summary>
    /// <response code="200">Latest credit assessment or null.</response>
    /// <response code="400">Access denied or invalid request.</response>
    [HttpGet("credit-score/{borrowerId:guid}")]
    [Authorize(Policy = PolicyNames.AI.CreditScore)]
    [ProducesResponseType(typeof(ApiResponse<CreditAssessmentDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiResponse<object>), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ApiResponse<object>), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetCreditAssessmentByBorrower(
        Guid borrowerId, CancellationToken cancellationToken)
    {
        LogGettingAssessment(borrowerId);
        var result = await _mediator.Send(
            new GetCreditAssessmentQuery(borrowerId, null), cancellationToken);

        if (result.IsFailure)
            return BadRequest(ApiResponse<object>.Fail(result.Error!));

        if (result.Value is null)
            return NotFound(ApiResponse<object>.Fail(
                "No credit assessment found for this borrower"));

        return Ok(ApiResponse<CreditAssessmentDto>.Ok(
            result.Value, "Credit assessment retrieved successfully"));
    }

    /// <summary>
    /// Get a credit assessment linked to a specific loan application.
    /// </summary>
    [HttpGet("credit-score/application/{applicationId:guid}")]
    [Authorize(Policy = PolicyNames.AI.CreditScore)]
    [ProducesResponseType(typeof(ApiResponse<CreditAssessmentDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiResponse<object>), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetCreditAssessmentByApplication(
        Guid applicationId, CancellationToken cancellationToken)
    {
        var result = await _mediator.Send(
            new GetCreditAssessmentQuery(null, applicationId), cancellationToken);

        if (result.IsFailure)
            return BadRequest(ApiResponse<object>.Fail(result.Error!));

        if (result.Value is null)
            return NotFound(ApiResponse<object>.Fail(
                "No credit assessment found for this application"));

        return Ok(ApiResponse<CreditAssessmentDto>.Ok(
            result.Value, "Credit assessment retrieved successfully"));
    }

    // ── Loan Recommendations ──────────────────────────────────────────────────

    /// <summary>
    /// Get AI loan product recommendations for a borrower.
    /// </summary>
    [HttpGet("recommendations/{borrowerId:guid}")]
    [Authorize(Policy = PolicyNames.AI.Recommendations)]
    [ProducesResponseType(typeof(ApiResponse<LoanRecommendationResponseDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiResponse<object>), StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> GetRecommendations(
        Guid borrowerId, CancellationToken cancellationToken)
    {
        LogGettingRecommendations(borrowerId);
        var result = await _mediator.Send(
            new GetLoanRecommendationsQuery(borrowerId), cancellationToken);

        if (result.IsFailure)
            return BadRequest(ApiResponse<object>.Fail(result.Error!));

        return Ok(ApiResponse<LoanRecommendationResponseDto>.Ok(
            result.Value!, "Recommendations retrieved successfully"));
    }

    // ── Anomaly Detection ─────────────────────────────────────────────────────

    /// <summary>
    /// Get anomaly alerts for a borrower.
    /// </summary>
    [HttpGet("anomalies/{borrowerId:guid}")]
    [Authorize(Policy = PolicyNames.AI.Anomalies)]
    [ProducesResponseType(typeof(ApiResponse<List<AnomalyAlertDto>>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiResponse<object>), StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> GetAnomalyAlerts(
        Guid borrowerId,
        [FromQuery] string? status = null,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 20,
        CancellationToken cancellationToken = default)
    {
        LogGettingAnomalies(borrowerId);
        page = Math.Max(1, page);
        pageSize = Math.Clamp(pageSize, 1, 100);

        var result = await _mediator.Send(
            new GetAnomalyAlertsQuery(borrowerId, status, page, pageSize), cancellationToken);

        if (result.IsFailure)
            return BadRequest(ApiResponse<object>.Fail(result.Error!));

        return Ok(ApiResponse<List<AnomalyAlertDto>>.Ok(
            result.Value!, "Anomaly alerts retrieved successfully"));
    }

    /// <summary>
    /// Dismiss an anomaly alert with a reason.
    /// </summary>
    [HttpPost("anomalies/{alertId:guid}/dismiss")]
    [Authorize(Policy = PolicyNames.AI.Anomalies)]
    [ProducesResponseType(typeof(ApiResponse<bool>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiResponse<object>), StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> DismissAnomalyAlert(
        Guid alertId,
        [FromBody] DismissAnomalyAlertRequest request,
        CancellationToken cancellationToken)
    {
        LogDismissingAnomaly(alertId);
        var result = await _mediator.Send(
            new DismissAnomalyAlertCommand(alertId, request.DismissalReason), cancellationToken);

        if (result.IsFailure)
            return BadRequest(ApiResponse<object>.Fail(result.Error!));

        return Ok(ApiResponse<bool>.Ok(true, "Anomaly alert dismissed"));
    }

    // ── Financial Health ──────────────────────────────────────────────────────

    /// <summary>
    /// Get financial health assessment for a borrower.
    /// </summary>
    [HttpGet("financial-health/{borrowerId:guid}")]
    [Authorize(Policy = PolicyNames.AI.FinancialHealth)]
    [ProducesResponseType(typeof(ApiResponse<FinancialHealthResponseDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiResponse<object>), StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> GetFinancialHealth(
        Guid borrowerId, CancellationToken cancellationToken)
    {
        LogGettingFinancialHealth(borrowerId);
        var result = await _mediator.Send(
            new GetFinancialHealthQuery(borrowerId), cancellationToken);

        if (result.IsFailure)
            return BadRequest(ApiResponse<object>.Fail(result.Error!));

        return Ok(ApiResponse<FinancialHealthResponseDto>.Ok(
            result.Value!, "Financial health assessment retrieved successfully"));
    }

    #region Logging

    [LoggerMessage(Level = LogLevel.Information, Message = "Requesting credit score for borrower {BorrowerId}")]
    private partial void LogRequestingCreditScore(Guid borrowerId);

    [LoggerMessage(Level = LogLevel.Information, Message = "Getting credit assessment for borrower {BorrowerId}")]
    private partial void LogGettingAssessment(Guid borrowerId);

    [LoggerMessage(Level = LogLevel.Information, Message = "Getting recommendations for borrower {BorrowerId}")]
    private partial void LogGettingRecommendations(Guid borrowerId);

    [LoggerMessage(Level = LogLevel.Information, Message = "Getting anomaly alerts for borrower {BorrowerId}")]
    private partial void LogGettingAnomalies(Guid borrowerId);

    [LoggerMessage(Level = LogLevel.Information, Message = "Dismissing anomaly alert {AlertId}")]
    private partial void LogDismissingAnomaly(Guid alertId);

    [LoggerMessage(Level = LogLevel.Information, Message = "Getting financial health for borrower {BorrowerId}")]
    private partial void LogGettingFinancialHealth(Guid borrowerId);

    #endregion
}
