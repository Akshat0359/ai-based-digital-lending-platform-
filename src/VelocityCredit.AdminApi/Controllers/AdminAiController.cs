using VelocityCredit.AdminApi.Authorization;
using VelocityCredit.Application.AI.Commands.DetectAnomalies;
using VelocityCredit.Application.AI.Commands.OverrideCreditAssessment;
using VelocityCredit.Application.AI.Queries.GetAdminCreditAssessment;
using VelocityCredit.Application.AI.Queries.GetAiDashboard;
using VelocityCredit.Application.AI.Queries.GetAllCreditAssessments;
using VelocityCredit.Contracts.AI;
using VelocityCredit.Contracts.Common;
using Asp.Versioning;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace VelocityCredit.AdminApi.Controllers;

/// <summary>
/// Admin endpoints for AI model management, credit score overrides,
/// anomaly detection, and chatbot usage statistics.
/// </summary>
[ApiController]
[Route("api/v{version:apiVersion}/admin/ai")]
[ApiVersion("1.0")]
[Produces("application/json")]
public partial class AdminAiController : ControllerBase
{
    private readonly IMediator _mediator;
    private readonly ILogger<AdminAiController> _logger;

    public AdminAiController(IMediator mediator, ILogger<AdminAiController> logger)
    {
        _mediator = mediator;
        _logger = logger;
    }

    // ── Dashboard ─────────────────────────────────────────────────────────────

    /// <summary>
    /// Get AI model performance dashboard data.
    /// </summary>
    [HttpGet("dashboard")]
    [Authorize(Policy = AdminPolicyNames.AI.ViewDashboard)]
    [ProducesResponseType(typeof(ApiResponse<AiDashboardResponseDto>), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetDashboard(CancellationToken cancellationToken)
    {
        LogGettingDashboard();
        var result = await _mediator.Send(new GetAiDashboardQuery(), cancellationToken);
        if (result.IsFailure)
            return BadRequest(ApiResponse<object>.Fail(result.Error!));

        return Ok(ApiResponse<AiDashboardResponseDto>.Ok(
            result.Value!, "AI dashboard retrieved successfully"));
    }

    // ── Credit Assessments ────────────────────────────────────────────────────

    /// <summary>
    /// List all credit assessments (paginated).
    /// </summary>
    [HttpGet("credit-scores")]
    [Authorize(Policy = AdminPolicyNames.AI.ViewCreditScores)]
    [ProducesResponseType(typeof(ApiResponse<PagedResult<CreditAssessmentDto>>), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetAllCreditScores(
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 20,
        CancellationToken cancellationToken = default)
    {
        LogGettingCreditScores(page, pageSize);
        page = Math.Max(1, page);
        pageSize = Math.Clamp(pageSize, 1, 100);

        var result = await _mediator.Send(
            new GetAllCreditAssessmentsQuery(page, pageSize), cancellationToken);

        if (result.IsFailure)
            return BadRequest(ApiResponse<object>.Fail(result.Error!));

        return Ok(ApiResponse<PagedResult<CreditAssessmentDto>>.Ok(
            result.Value!, "Credit assessments retrieved successfully"));
    }

    /// <summary>
    /// Get a specific credit assessment with full details (including DefaultProbability and SHAP).
    /// </summary>
    [HttpGet("credit-scores/{id:guid}")]
    [Authorize(Policy = AdminPolicyNames.AI.ViewCreditScores)]
    [ProducesResponseType(typeof(ApiResponse<CreditAssessmentDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiResponse<object>), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetCreditScore(
        Guid id, CancellationToken cancellationToken)
    {
        var result = await _mediator.Send(
            new GetAdminCreditAssessmentQuery(id), cancellationToken);

        if (result.IsFailure)
            return BadRequest(ApiResponse<object>.Fail(result.Error!));

        if (result.Value is null)
            return NotFound(ApiResponse<object>.Fail(
                $"Credit assessment {id} not found"));

        return Ok(ApiResponse<CreditAssessmentDto>.Ok(
            result.Value, "Credit assessment retrieved successfully"));
    }

    /// <summary>
    /// Override a credit assessment with an admin-supplied reason and adjusted score.
    /// </summary>
    [HttpPut("credit-scores/{id:guid}/override")]
    [Authorize(Policy = AdminPolicyNames.AI.OverrideCreditScore)]
    [ProducesResponseType(typeof(ApiResponse<bool>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiResponse<object>), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ApiResponse<object>), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> OverrideCreditScore(
        Guid id,
        [FromBody] OverrideCreditAssessmentRequest request,
        CancellationToken cancellationToken)
    {
        LogOverridingCreditScore(id);
        var command = new OverrideCreditAssessmentCommand(
            id, request.OverrideReason, request.AdjustedRiskLevel,
            request.AdjustedVelocityScore);

        var result = await _mediator.Send(command, cancellationToken);
        if (result.IsFailure)
        {
            if (result.Error!.Contains("not found", StringComparison.OrdinalIgnoreCase))
                return NotFound(ApiResponse<object>.Fail(result.Error!));

            return BadRequest(ApiResponse<object>.Fail(result.Error!));
        }

        return Ok(ApiResponse<bool>.Ok(true, "Credit assessment overridden successfully"));
    }

    // ── Anomaly Detection ─────────────────────────────────────────────────────

    /// <summary>
    /// Trigger anomaly detection for a specific borrower.
    /// </summary>
    [HttpPost("anomalies/run")]
    [Authorize(Policy = AdminPolicyNames.AI.ManageAnomalies)]
    [ProducesResponseType(typeof(ApiResponse<AnomalyDetectionResponseDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiResponse<object>), StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> RunAnomalyDetection(
        [FromBody] TriggerAnomalyDetectionRequest request,
        CancellationToken cancellationToken)
    {
        LogRunningAnomalyDetection(request.BorrowerId);
        var command = new DetectAnomaliesCommand(
            request.BorrowerId, request.TransactionLogId);

        var result = await _mediator.Send(command, cancellationToken);
        if (result.IsFailure)
            return BadRequest(ApiResponse<object>.Fail(result.Error!));

        return Ok(ApiResponse<AnomalyDetectionResponseDto>.Ok(
            result.Value!, "Anomaly detection completed"));
    }

    #region Logging

    [LoggerMessage(Level = LogLevel.Information, Message = "Admin requesting AI dashboard")]
    private partial void LogGettingDashboard();

    [LoggerMessage(Level = LogLevel.Information, Message = "Admin listing credit scores (page {Page}, size {Size})")]
    private partial void LogGettingCreditScores(int page, int size);

    [LoggerMessage(Level = LogLevel.Information, Message = "Admin overriding credit score {Id}")]
    private partial void LogOverridingCreditScore(Guid id);

    [LoggerMessage(Level = LogLevel.Information, Message = "Admin running anomaly detection for borrower {BorrowerId}")]
    private partial void LogRunningAnomalyDetection(Guid borrowerId);

    #endregion
}
