using VelocityCredit.Api.Authorization;
using VelocityCredit.Application.Lending.Queries.Loan;
using VelocityCredit.Contracts.Common;
using VelocityCredit.Contracts.Lending;
using VelocityCredit.Domain.Enums;
using Asp.Versioning;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace VelocityCredit.Api.Controllers;

/// <summary>
/// Loan management endpoints for borrowers.
/// Covers loan list, detail, repayment schedule, and borrower dashboard.
/// All endpoints require authentication; ownership is enforced in the CQRS handlers.
/// </summary>
[ApiController]
[Route("api/v{version:apiVersion}/loans")]
[ApiVersion("1.0")]
[Authorize(Policy = PolicyNames.Loans.ViewOwn)]
[Produces("application/json")]
public partial class LoansController : ControllerBase
{
    private readonly IMediator _mediator;
    private readonly ILogger<LoansController> _logger;

    public LoansController(IMediator mediator, ILogger<LoansController> logger)
    {
        _mediator = mediator;
        _logger = logger;
    }

    /// <summary>
    /// Returns a paged list of the current user's loans.
    /// </summary>
    /// <param name="status">Optional status filter.</param>
    /// <param name="pageNumber">Page number (1-based, default 1).</param>
    /// <param name="pageSize">Page size (default 20, max 100).</param>
    /// <response code="200">Paged list of loan summaries.</response>
    [HttpGet("my")]
    [ProducesResponseType(typeof(ApiResponse<PagedResult<LoanSummaryDto>>), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetMyLoans(
        [FromQuery] LoanStatus? status = null,
        [FromQuery] int pageNumber = 1,
        [FromQuery] int pageSize = 20,
        CancellationToken cancellationToken = default)
    {
        pageNumber = Math.Max(1, pageNumber);
        pageSize = Math.Clamp(pageSize, 1, 100);

        var result = await _mediator.Send(new GetMyLoansQuery(status, pageNumber, pageSize), cancellationToken);
        return Ok(ApiResponse<PagedResult<LoanSummaryDto>>.Ok(result, "Loans retrieved successfully"));
    }

    /// <summary>
    /// Returns full detail of a loan including EMI schedule and status history.
    /// Borrowers can only view their own loans.
    /// </summary>
    /// <param name="id">Loan ID.</param>
    /// <response code="200">Loan detail.</response>
    /// <response code="404">Loan not found or access denied.</response>
    [HttpGet("{id:guid}")]
    [ProducesResponseType(typeof(ApiResponse<LoanDetailDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiResponse<object>), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetLoan(Guid id, CancellationToken cancellationToken)
    {
        LogGettingLoan(id);
        var result = await _mediator.Send(new GetLoanByIdQuery(id, IsAdmin: false), cancellationToken);
        if (result is null)
            return NotFound(ApiResponse<object>.Fail($"Loan {id} not found"));

        return Ok(ApiResponse<LoanDetailDto>.Ok(result, "Loan retrieved successfully"));
    }

    /// <summary>
    /// Returns the full EMI repayment schedule for a loan.
    /// </summary>
    /// <param name="id">Loan ID.</param>
    /// <response code="200">List of EMI installments.</response>
    /// <response code="404">Loan not found or access denied.</response>
    [HttpGet("{id:guid}/schedule")]
    [ProducesResponseType(typeof(ApiResponse<List<EmiDto>>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiResponse<object>), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetRepaymentSchedule(Guid id, CancellationToken cancellationToken)
    {
        LogGettingSchedule(id);
        var result = await _mediator.Send(new GetRepaymentScheduleQuery(id, IsAdmin: false), cancellationToken);
        if (result is null)
            return NotFound(ApiResponse<object>.Fail($"Loan {id} not found"));

        return Ok(ApiResponse<List<EmiDto>>.Ok(result, "Repayment schedule retrieved successfully"));
    }

    /// <summary>
    /// Returns the borrower dashboard summary: KYC status, active loans, next EMI, and overdue summary.
    /// </summary>
    /// <response code="200">Dashboard summary data.</response>
    [HttpGet("dashboard")]
    [ProducesResponseType(typeof(ApiResponse<DashboardSummaryDto>), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetDashboard(CancellationToken cancellationToken)
    {
        LogGettingDashboard();
        var result = await _mediator.Send(new GetDashboardSummaryQuery(), cancellationToken);
        return Ok(ApiResponse<DashboardSummaryDto>.Ok(result, "Dashboard summary retrieved successfully"));
    }

    #region Logging

    [LoggerMessage(Level = LogLevel.Information, Message = "Getting loan {LoanId}")]
    private partial void LogGettingLoan(Guid loanId);

    [LoggerMessage(Level = LogLevel.Information, Message = "Getting repayment schedule for loan {LoanId}")]
    private partial void LogGettingSchedule(Guid loanId);

    [LoggerMessage(Level = LogLevel.Information, Message = "Getting dashboard summary for current user")]
    private partial void LogGettingDashboard();

    #endregion
}
