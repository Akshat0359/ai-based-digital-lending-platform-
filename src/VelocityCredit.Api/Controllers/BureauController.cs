using Asp.Versioning;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using VelocityCredit.Api.Authorization;
using VelocityCredit.Application.Abstractions;
using VelocityCredit.Application.Lending.Commands.Borrower;
using VelocityCredit.Contracts.Common;
using VelocityCredit.Contracts.Lending;
using VelocityCredit.Domain.Enums;
using VelocityCredit.SharedKernel.Constants;

namespace VelocityCredit.Api.Controllers;

/// <summary>
/// Bureau score endpoints. Borrowers may trigger a (cached or fresh) bureau
/// check for themselves; admins may force a re-pull for any borrower and
/// inspect the audit history.
/// </summary>
[ApiController]
[Route("api/v{version:apiVersion}/borrower/bureau-check")]
[ApiVersion("1.0")]
[Produces("application/json")]
public sealed class BureauController : ControllerBase
{
    private readonly IMediator _mediator;
    private readonly IUnitOfWork _unitOfWork;
    private readonly ILogger<BureauController> _logger;

    public BureauController(
        IMediator mediator,
        IUnitOfWork unitOfWork,
        ILogger<BureauController> logger)
    {
        _mediator = mediator;
        _unitOfWork = unitOfWork;
        _logger = logger;
    }

    /// <summary>
    /// Triggers a bureau score fetch for the currently authenticated
    /// borrower. Returns the current cached score without contacting the
    /// provider when a valid score already exists; set
    /// <paramref name="force"/> to <c>true</c> to bypass the cache
    /// (admin-only).
    /// </summary>
    /// <param name="force">
    /// Bypass the validity-window cache. When <c>true</c> the caller must
    /// hold the admin role.
    /// </param>
    /// <response code="200">Score returned (from cache or a fresh fetch).</response>
    /// <response code="400">Pre-conditions failed (missing PAN, KYC not submitted, borrower not found).</response>
    /// <response code="403"><paramref name="force"/>=true without admin role.</response>
    /// <response code="429">Per-user rate limit (3/min) exceeded.</response>
    [HttpPost]
    [Authorize(Policy = PolicyNames.Borrower.ManageOwn)]
    [EnableRateLimiting("bureau-check")]
    [ProducesResponseType(typeof(ApiResponse<BureauCheckResultDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiResponse<object>), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status429TooManyRequests)]
    public async Task<IActionResult> RunForSelf(
        [FromQuery] bool force = false,
        CancellationToken cancellationToken = default)
    {
        if (force && !User.IsInRole(RoleNames.Administrator) && !User.IsInRole(RoleNames.SuperAdmin))
            return Forbid();

        // Resolve the caller's borrower id. The handler also enforces
        // ownership, but resolving here lets us reject missing profiles
        // with a 400 before going through the handler.
        var userIdClaim = User.FindFirst(System.Security.Claims.ClaimTypes.NameIdentifier)?.Value;
        if (!Guid.TryParse(userIdClaim, out var userId))
            return BadRequest(ApiResponse<object>.Fail("Invalid authentication token."));

        var borrower = await _unitOfWork.Borrowers.GetByUserIdAsync(userId, cancellationToken);
        if (borrower is null)
            return BadRequest(ApiResponse<object>.Fail(
                "Borrower profile not found. Please complete onboarding first."));

        var result = await _mediator.Send(
            new RunBureauCheckCommand(borrower.Id, Force: force, AllowAnyBorrower: false),
            cancellationToken);

        if (!result.IsSuccess)
            return BadRequest(ApiResponse<object>.Fail(result.Error!));

        var label = result.Value!.FromCache ? "cached score" : "fresh bureau score";
        return Ok(ApiResponse<BureauCheckResultDto>.Ok(
            result.Value!,
            $"Bureau check completed — returned a {label}."));
    }

    /// <summary>
    /// Admin-only: trigger a bureau check for any borrower. Supports
    /// <c>?force=true</c> to bypass the validity cache (the intended path
    /// for admin ops).
    /// </summary>
    [HttpPost("{borrowerId:guid}")]
    [Authorize(Policy = PolicyNames.RequireAdminRole)]
    [ProducesResponseType(typeof(ApiResponse<BureauCheckResultDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiResponse<object>), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    public async Task<IActionResult> RunForBorrower(
        [FromRoute] Guid borrowerId,
        [FromQuery] bool force = true,
        CancellationToken cancellationToken = default)
    {
        var result = await _mediator.Send(
            new RunBureauCheckCommand(borrowerId, Force: force, AllowAnyBorrower: true),
            cancellationToken);

        if (!result.IsSuccess)
            return BadRequest(ApiResponse<object>.Fail(result.Error!));

        var label = result.Value!.FromCache ? "cached score" : "fresh bureau score";
        return Ok(ApiResponse<BureauCheckResultDto>.Ok(
            result.Value!,
            $"Bureau check completed for borrower {borrowerId} — returned a {label}."));
    }

    /// <summary>
    /// Admin-only: returns the recent bureau-check audit history for a
    /// borrower (successes and failures), newest first.
    /// </summary>
    [HttpGet("{borrowerId:guid}/history")]
    [Authorize(Policy = PolicyNames.RequireAdminRole)]
    [ProducesResponseType(typeof(ApiResponse<IReadOnlyList<BureauCheckHistoryDto>>), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetHistory(
        [FromRoute] Guid borrowerId,
        [FromQuery] int take = 50,
        CancellationToken cancellationToken = default)
    {
        // Sensible clamp so a caller cannot request an unbounded page.
        take = Math.Clamp(take, 1, 200);

        var rows = await _unitOfWork.BureauCheckHistory
            .GetRecentByBorrowerIdAsync(borrowerId, take, cancellationToken);

        var dto = rows.Select(r => new BureauCheckHistoryDto
        {
            Id = r.Id,
            BorrowerId = r.BorrowerId,
            IsSuccess = r.IsSuccess,
            Score = r.Score,
            Source = r.Source,
            ProviderReference = r.ProviderReference,
            CheckedAtUtc = r.CheckedAtUtc,
            ValidityDays = r.Validity?.TotalDays,
            FailureReason = r.FailureReason?.ToString(),
            ErrorMessage = r.ErrorMessage,
        }).ToList();

        return Ok(ApiResponse<IReadOnlyList<BureauCheckHistoryDto>>.Ok(
            dto,
            $"Returned {dto.Count} bureau-check history row(s)."));
    }
}

/// <summary>DTO for admin bureau-history responses.</summary>
public sealed class BureauCheckHistoryDto
{
    public Guid Id { get; init; }
    public Guid BorrowerId { get; init; }
    public bool IsSuccess { get; init; }
    public int? Score { get; init; }
    public BureauScoreSource Source { get; init; }
    public string? ProviderReference { get; init; }
    public DateTime CheckedAtUtc { get; init; }
    public double? ValidityDays { get; init; }
    public string? FailureReason { get; init; }
    public string? ErrorMessage { get; init; }
}
