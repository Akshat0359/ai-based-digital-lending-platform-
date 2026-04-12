using VelocityCredit.Api.Authorization;
using VelocityCredit.Application.Lending.Commands.Borrower;
using VelocityCredit.Application.Lending.Queries.Borrower;
using VelocityCredit.Contracts.Common;
using VelocityCredit.Contracts.Lending;
using Asp.Versioning;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace VelocityCredit.Api.Controllers;

/// <summary>
/// Borrower profile and KYC management endpoints.
/// All endpoints require authentication; resource-level ownership is enforced in the CQRS handlers.
/// </summary>
[ApiController]
[Route("api/v{version:apiVersion}/borrower")]
[ApiVersion("1.0")]
[Authorize(Policy = PolicyNames.Borrower.ManageOwn)]
[Produces("application/json")]
public partial class BorrowerController : ControllerBase
{
    private readonly IMediator _mediator;
    private readonly ILogger<BorrowerController> _logger;

    public BorrowerController(IMediator mediator, ILogger<BorrowerController> logger)
    {
        _mediator = mediator;
        _logger = logger;
    }

    /// <summary>
    /// Returns the borrower profile for the currently authenticated user.
    /// </summary>
    /// <response code="200">Borrower profile returned.</response>
    /// <response code="404">No borrower profile exists for this user yet.</response>
    [HttpGet("profile")]
    [ProducesResponseType(typeof(ApiResponse<BorrowerProfileDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiResponse<object>), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetProfile(CancellationToken cancellationToken)
    {
        LogGettingProfile();
        var profile = await _mediator.Send(new GetBorrowerProfileQuery(), cancellationToken);
        if (profile is null)
            return NotFound(ApiResponse<object>.Fail("Borrower profile not found. Complete onboarding first."));

        return Ok(ApiResponse<BorrowerProfileDto>.Ok(profile, "Borrower profile retrieved successfully"));
    }

    /// <summary>
    /// Creates a new borrower profile for the currently authenticated user.
    /// The Aadhaar number is hashed server-side and never stored in plaintext.
    /// </summary>
    /// <response code="201">Profile created.</response>
    /// <response code="400">Validation error or profile already exists.</response>
    [HttpPost("profile")]
    [ProducesResponseType(typeof(ApiResponse<BorrowerProfileDto>), StatusCodes.Status201Created)]
    [ProducesResponseType(typeof(ApiResponse<object>), StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> CreateProfile(
        [FromBody] CreateBorrowerProfileRequest request,
        CancellationToken cancellationToken)
    {
        LogCreatingProfile();
        var command = new CreateBorrowerProfileCommand(
            request.FirstName,
            request.LastName,
            request.DateOfBirth,
            request.Gender,
            request.PanNumber,
            request.AadhaarNumber,
            request.PhoneNumber,
            request.Email,
            request.AddressLine1,
            request.AddressLine2,
            request.City,
            request.State,
            request.PinCode,
            request.EmploymentType,
            request.EmployerName,
            request.MonthlyIncome,
            request.ExistingEmiAmount);

        var result = await _mediator.Send(command, cancellationToken);
        if (!result.IsSuccess)
            return BadRequest(ApiResponse<object>.Fail(result.Error!));

        LogProfileCreated(result.Value!.Id);
        return CreatedAtAction(
            nameof(GetProfile),
            new { version = "1.0" },
            ApiResponse<BorrowerProfileDto>.Ok(result.Value!, "Borrower profile created successfully"));
    }

    /// <summary>
    /// Updates the current user's borrower profile.
    /// PAN and Aadhaar cannot be changed after creation. Updating key fields resets KYC status.
    /// </summary>
    /// <response code="200">Profile updated.</response>
    /// <response code="400">Validation error.</response>
    /// <response code="409">Concurrency conflict — another update occurred simultaneously.</response>
    [HttpPut("profile")]
    [ProducesResponseType(typeof(ApiResponse<BorrowerProfileDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiResponse<object>), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ApiResponse<object>), StatusCodes.Status409Conflict)]
    public async Task<IActionResult> UpdateProfile(
        [FromBody] UpdateBorrowerProfileRequest request,
        CancellationToken cancellationToken)
    {
        LogUpdatingProfile();
        var command = new UpdateBorrowerProfileCommand(
            request.FirstName,
            request.LastName,
            request.DateOfBirth,
            request.Gender,
            request.PhoneNumber,
            request.Email,
            request.AddressLine1,
            request.AddressLine2,
            request.City,
            request.State,
            request.PinCode,
            request.EmploymentType,
            request.EmployerName,
            request.MonthlyIncome,
            request.ExistingEmiAmount,
            request.RowVersion);

        var result = await _mediator.Send(command, cancellationToken);
        if (!result.IsSuccess)
            return BadRequest(ApiResponse<object>.Fail(result.Error!));

        return Ok(ApiResponse<BorrowerProfileDto>.Ok(result.Value!, "Borrower profile updated successfully"));
    }

    /// <summary>
    /// Submits the current user's KYC for admin verification.
    /// Transitions KYC status from Pending/Rejected → Submitted.
    /// </summary>
    /// <response code="200">KYC submitted for review.</response>
    /// <response code="400">KYC already submitted or verified.</response>
    [HttpPost("kyc/submit")]
    [ProducesResponseType(typeof(ApiResponse<BorrowerProfileDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiResponse<object>), StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> SubmitKyc(CancellationToken cancellationToken)
    {
        LogSubmittingKyc();
        var result = await _mediator.Send(new SubmitKycCommand(), cancellationToken);
        if (!result.IsSuccess)
            return BadRequest(ApiResponse<object>.Fail(result.Error!));

        return Ok(ApiResponse<BorrowerProfileDto>.Ok(result.Value!, "KYC submitted for verification"));
    }

    #region Logging

    [LoggerMessage(Level = LogLevel.Information, Message = "Getting borrower profile for current user")]
    private partial void LogGettingProfile();

    [LoggerMessage(Level = LogLevel.Information, Message = "Creating borrower profile for current user")]
    private partial void LogCreatingProfile();

    [LoggerMessage(Level = LogLevel.Information, Message = "Borrower profile created with ID {BorrowerId}")]
    private partial void LogProfileCreated(Guid borrowerId);

    [LoggerMessage(Level = LogLevel.Information, Message = "Updating borrower profile for current user")]
    private partial void LogUpdatingProfile();

    [LoggerMessage(Level = LogLevel.Information, Message = "Submitting KYC for current user")]
    private partial void LogSubmittingKyc();

    #endregion
}
