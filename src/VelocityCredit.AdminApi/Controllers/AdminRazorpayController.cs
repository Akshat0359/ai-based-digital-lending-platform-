using Asp.Versioning;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using VelocityCredit.AdminApi.Authorization;
using VelocityCredit.Application.Payments.Queries;
using VelocityCredit.Contracts.Common;
using VelocityCredit.Contracts.Payments;

namespace VelocityCredit.AdminApi.Controllers;

/// <summary>
/// Admin endpoints exposing read-only Razorpay diagnostics. Phase 03 §20.2 (A15).
/// </summary>
[ApiController]
[Route("api/v{version:apiVersion}/admin/razorpay")]
[ApiVersion("1.0")]
[Authorize]
[Produces("application/json")]
public class AdminRazorpayController : ControllerBase
{
    private readonly IMediator _mediator;

    public AdminRazorpayController(IMediator mediator)
    {
        _mediator = mediator;
    }

    /// <summary>
    /// Returns the read-only Razorpay configuration snapshot
    /// (mode, masked key id, webhook fingerprint, polling toggles, …).
    /// Secrets are NEVER returned. Phase 03 §23.6.
    /// </summary>
    [HttpGet("settings")]
    [Authorize(Policy = AdminPolicyNames.Diagnostics.View)]
    [ProducesResponseType(typeof(ApiResponse<RazorpaySettingsDto>), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetSettings(CancellationToken cancellationToken)
    {
        var result = await _mediator.Send(new GetRazorpaySettingsQuery(), cancellationToken);
        if (!result.IsSuccess)
            return BadRequest(ApiResponse<object>.Fail(result.Error!));
        return Ok(ApiResponse<RazorpaySettingsDto>.Ok(
            result.Value!, "Razorpay settings retrieved successfully"));
    }
}
