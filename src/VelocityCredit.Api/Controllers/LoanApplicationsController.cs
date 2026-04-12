using VelocityCredit.Api.Authorization;
using VelocityCredit.Application.Lending.Commands.Guarantor;
using VelocityCredit.Application.Lending.Commands.LoanApplication;
using VelocityCredit.Application.Lending.Queries.LoanApplication;
using VelocityCredit.Contracts.Common;
using VelocityCredit.Contracts.Lending;
using VelocityCredit.Domain.Enums;
using Asp.Versioning;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace VelocityCredit.Api.Controllers;

/// <summary>
/// Loan application lifecycle endpoints for borrowers.
/// Covers creation, wizard step saves, submission, cancellation, and guarantor management.
/// All endpoints require authentication; ownership is enforced in the CQRS handlers.
/// </summary>
[ApiController]
[Route("api/v{version:apiVersion}/applications")]
[ApiVersion("1.0")]
[Authorize(Policy = PolicyNames.LoanApplications.ManageOwn)]
[Produces("application/json")]
public partial class LoanApplicationsController : ControllerBase
{
    private readonly IMediator _mediator;
    private readonly ILogger<LoanApplicationsController> _logger;

    public LoanApplicationsController(IMediator mediator, ILogger<LoanApplicationsController> logger)
    {
        _mediator = mediator;
        _logger = logger;
    }

    // ── Queries ──────────────────────────────────────────────────────────────

    /// <summary>
    /// Returns a paged list of the current user's loan applications.
    /// </summary>
    /// <param name="status">Optional status filter.</param>
    /// <param name="pageNumber">Page number (1-based, default 1).</param>
    /// <param name="pageSize">Page size (default 20, max 100).</param>
    /// <response code="200">Paged list of loan application summaries.</response>
    [HttpGet("my")]
    [ProducesResponseType(typeof(ApiResponse<PagedResult<LoanApplicationSummaryDto>>), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetMyApplications(
        [FromQuery] ApplicationStatus? status = null,
        [FromQuery] int pageNumber = 1,
        [FromQuery] int pageSize = 20,
        CancellationToken cancellationToken = default)
    {
        pageNumber = Math.Max(1, pageNumber);
        pageSize = Math.Clamp(pageSize, 1, 100);

        var result = await _mediator.Send(
            new GetMyApplicationsQuery(status, pageNumber, pageSize),
            cancellationToken);

        return Ok(ApiResponse<PagedResult<LoanApplicationSummaryDto>>.Ok(
            result, "Applications retrieved successfully"));
    }

    /// <summary>
    /// Returns full detail of a loan application.
    /// Borrowers can only view their own applications.
    /// </summary>
    /// <param name="id">Application ID.</param>
    /// <response code="200">Application detail.</response>
    /// <response code="404">Application not found or access denied.</response>
    [HttpGet("{id:guid}")]
    [ProducesResponseType(typeof(ApiResponse<LoanApplicationDetailDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiResponse<object>), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetApplication(Guid id, CancellationToken cancellationToken)
    {
        LogGettingApplication(id);
        var result = await _mediator.Send(new GetLoanApplicationByIdQuery(id, IsAdmin: false), cancellationToken);
        if (result is null)
            return NotFound(ApiResponse<object>.Fail($"Application {id} not found"));

        return Ok(ApiResponse<LoanApplicationDetailDto>.Ok(result, "Application retrieved successfully"));
    }

    // ── Commands ─────────────────────────────────────────────────────────────

    /// <summary>
    /// Creates a new loan application in Draft status.
    /// The borrower must have a KYC-verified profile to proceed.
    /// </summary>
    /// <response code="201">Application created in Draft status.</response>
    /// <response code="400">Validation error, KYC not verified, or product not found.</response>
    [HttpPost]
    [ProducesResponseType(typeof(ApiResponse<LoanApplicationDetailDto>), StatusCodes.Status201Created)]
    [ProducesResponseType(typeof(ApiResponse<object>), StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> CreateApplication(
        [FromBody] CreateLoanApplicationRequest request,
        CancellationToken cancellationToken)
    {
        LogCreatingApplication(request.LoanProductId);
        var command = new CreateLoanApplicationCommand(
            request.LoanProductId,
            request.RequestedAmount,
            request.RequestedTenureMonths,
            request.Purpose);

        var result = await _mediator.Send(command, cancellationToken);
        if (!result.IsSuccess)
            return BadRequest(ApiResponse<object>.Fail(result.Error!));

        LogApplicationCreated(result.Value!.Id);
        return CreatedAtAction(
            nameof(GetApplication),
            new { id = result.Value!.Id, version = "1.0" },
            ApiResponse<LoanApplicationDetailDto>.Ok(result.Value!, "Application created successfully"));
    }

    /// <summary>
    /// Auto-saves data for a wizard step. Application must be in Draft status.
    /// </summary>
    /// <param name="id">Application ID.</param>
    /// <param name="request">Step number and JSON data blob.</param>
    /// <response code="200">Step saved.</response>
    /// <response code="400">Application not in Draft status or validation error.</response>
    [HttpPut("{id:guid}/step")]
    [ProducesResponseType(typeof(ApiResponse<LoanApplicationDetailDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiResponse<object>), StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> SaveStep(
        Guid id,
        [FromBody] UpdateApplicationStepRequest request,
        CancellationToken cancellationToken)
    {
        LogSavingStep(id, request.StepNumber);
        var command = new UpdateApplicationStepCommand(id, request.StepNumber, request.StepData);
        var result = await _mediator.Send(command, cancellationToken);
        if (!result.IsSuccess)
            return BadRequest(ApiResponse<object>.Fail(result.Error!));

        return Ok(ApiResponse<LoanApplicationDetailDto>.Ok(result.Value!, "Step saved successfully"));
    }

    /// <summary>
    /// Submits a Draft application for admin review.
    /// Transitions status: Draft → Submitted.
    /// </summary>
    /// <param name="id">Application ID.</param>
    /// <response code="200">Application submitted for review.</response>
    /// <response code="400">Application not in Draft status or missing required documents.</response>
    [HttpPost("{id:guid}/submit")]
    [ProducesResponseType(typeof(ApiResponse<LoanApplicationDetailDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiResponse<object>), StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> SubmitApplication(Guid id, CancellationToken cancellationToken)
    {
        LogSubmittingApplication(id);
        var result = await _mediator.Send(
            new SubmitLoanApplicationCommand(id), cancellationToken);
        if (!result.IsSuccess)
            return BadRequest(ApiResponse<object>.Fail(result.Error!));

        return Ok(ApiResponse<LoanApplicationDetailDto>.Ok(result.Value!, "Application submitted for review"));
    }

    /// <summary>
    /// Cancels a loan application. Allowed from Draft, Submitted, or Approved status.
    /// </summary>
    /// <param name="id">Application ID.</param>
    /// <param name="request">Optional cancellation reason.</param>
    /// <response code="200">Application cancelled.</response>
    /// <response code="400">Application cannot be cancelled in its current status.</response>
    [HttpPost("{id:guid}/cancel")]
    [ProducesResponseType(typeof(ApiResponse<LoanApplicationDetailDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiResponse<object>), StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> CancelApplication(
        Guid id,
        [FromBody] CancelApplicationRequest request,
        CancellationToken cancellationToken)
    {
        LogCancellingApplication(id);
        var result = await _mediator.Send(
            new CancelLoanApplicationCommand(id, request.CancellationReason), cancellationToken);
        if (!result.IsSuccess)
            return BadRequest(ApiResponse<object>.Fail(result.Error!));

        return Ok(ApiResponse<LoanApplicationDetailDto>.Ok(result.Value!, "Application cancelled"));
    }

    // ── Guarantor management ─────────────────────────────────────────────────

    /// <summary>
    /// Adds a guarantor to a Draft loan application. Maximum 2 guarantors per application.
    /// </summary>
    /// <param name="id">Application ID.</param>
    /// <param name="request">Guarantor details.</param>
    /// <response code="201">Guarantor added.</response>
    /// <response code="400">Application not in Draft status, max guarantors reached, or validation error.</response>
    [HttpPost("{id:guid}/guarantors")]
    [ProducesResponseType(typeof(ApiResponse<GuarantorDto>), StatusCodes.Status201Created)]
    [ProducesResponseType(typeof(ApiResponse<object>), StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> AddGuarantor(
        Guid id,
        [FromBody] AddGuarantorRequest request,
        CancellationToken cancellationToken)
    {
        LogAddingGuarantor(id);
        var command = new AddGuarantorCommand(
            id,
            request.Name,
            request.Relationship,
            request.PhoneNumber,
            request.Email,
            request.PanNumber,
            request.EmploymentType,
            request.MonthlyIncome,
            DocumentId: null);

        var result = await _mediator.Send(command, cancellationToken);
        if (!result.IsSuccess)
            return BadRequest(ApiResponse<object>.Fail(result.Error!));

        return StatusCode(StatusCodes.Status201Created,
            ApiResponse<GuarantorDto>.Ok(result.Value!, "Guarantor added successfully"));
    }

    /// <summary>
    /// Removes a guarantor from a Draft loan application.
    /// </summary>
    /// <param name="id">Application ID (used for route clarity; ownership enforced in handler).</param>
    /// <param name="guarantorId">Guarantor ID to remove.</param>
    /// <response code="200">Guarantor removed.</response>
    /// <response code="400">Application not in Draft status or guarantor not found.</response>
    [HttpDelete("{id:guid}/guarantors/{guarantorId:guid}")]
    [ProducesResponseType(typeof(ApiResponse<object>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiResponse<object>), StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> RemoveGuarantor(
        Guid id,
        Guid guarantorId,
        CancellationToken cancellationToken)
    {
        LogRemovingGuarantor(id, guarantorId);
        var result = await _mediator.Send(new RemoveGuarantorCommand(guarantorId), cancellationToken);
        if (!result.IsSuccess)
            return BadRequest(ApiResponse<object>.Fail(result.Error!));

        return Ok(ApiResponse<object>.Ok(new { }, "Guarantor removed successfully"));
    }

    #region Logging

    [LoggerMessage(Level = LogLevel.Information, Message = "Getting application {ApplicationId}")]
    private partial void LogGettingApplication(Guid applicationId);

    [LoggerMessage(Level = LogLevel.Information, Message = "Creating application for product {ProductId}")]
    private partial void LogCreatingApplication(Guid productId);

    [LoggerMessage(Level = LogLevel.Information, Message = "Application created with ID {ApplicationId}")]
    private partial void LogApplicationCreated(Guid applicationId);

    [LoggerMessage(Level = LogLevel.Information, Message = "Saving step for application {ApplicationId}, step {StepNumber}")]
    private partial void LogSavingStep(Guid applicationId, int stepNumber);

    [LoggerMessage(Level = LogLevel.Information, Message = "Submitting application {ApplicationId}")]
    private partial void LogSubmittingApplication(Guid applicationId);

    [LoggerMessage(Level = LogLevel.Information, Message = "Cancelling application {ApplicationId}")]
    private partial void LogCancellingApplication(Guid applicationId);

    [LoggerMessage(Level = LogLevel.Information, Message = "Adding guarantor to application {ApplicationId}")]
    private partial void LogAddingGuarantor(Guid applicationId);

    [LoggerMessage(Level = LogLevel.Information, Message = "Removing guarantor {GuarantorId} from application {ApplicationId}")]
    private partial void LogRemovingGuarantor(Guid applicationId, Guid guarantorId);

    #endregion
}
