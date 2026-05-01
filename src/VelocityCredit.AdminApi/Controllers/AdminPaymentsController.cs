using VelocityCredit.AdminApi.Authorization;
using VelocityCredit.Application.Admin.Commands.Reconciliation;
using VelocityCredit.Application.Payments.Commands;
using VelocityCredit.Application.Payments.Queries;
using VelocityCredit.Contracts.Common;
using VelocityCredit.Contracts.Payments;
using VelocityCredit.Domain.Enums;
using Asp.Versioning;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace VelocityCredit.AdminApi.Controllers;

/// <summary>
/// Admin endpoints for payment management including viewing, refunding, and reconciliation.
/// Per-method authorization controls access to individual operations.
/// </summary>
[ApiController]
[Route("api/v{version:apiVersion}/admin/payments")]
[ApiVersion("1.0")]
[Produces("application/json")]
public partial class AdminPaymentsController : ControllerBase
{
    private readonly IMediator _mediator;
    private readonly ILogger<AdminPaymentsController> _logger;

    public AdminPaymentsController(IMediator mediator, ILogger<AdminPaymentsController> logger)
    {
        _mediator = mediator;
        _logger = logger;
    }

    // ── Queries ───────────────────────────────────────────────────────────────

    /// <summary>
    /// Returns a paged list of payments with optional filters.
    /// Requires: Administrator or Manager role.
    /// </summary>
    /// <param name="status">Filter by payment status.</param>
    /// <param name="loanId">Filter by loan ID.</param>
    /// <param name="pageNumber">Page number (1-based).</param>
    /// <param name="pageSize">Page size (max 100).</param>
    /// <response code="200">Paged list of payment summaries.</response>
    [HttpGet]
    [Authorize(Policy = AdminPolicyNames.Payments.View)]
    [ProducesResponseType(typeof(ApiResponse<PagedResult<PaymentSummaryDto>>), StatusCodes.Status200OK)]
    public async Task<IActionResult> ListPayments(
        [FromQuery] PaymentStatus? status = null,
        [FromQuery] Guid? loanId = null,
        [FromQuery] int pageNumber = 1,
        [FromQuery] int pageSize = 20,
        CancellationToken cancellationToken = default)
    {
        pageNumber = Math.Max(1, pageNumber);
        pageSize = Math.Clamp(pageSize, 1, 100);

        LogListingPayments(pageNumber, pageSize, status, loanId);

        var result = await _mediator.Send(
            new GetPaymentHistoryQuery(loanId, status, pageNumber, pageSize),
            cancellationToken);

        if (!result.IsSuccess)
            return BadRequest(ApiResponse<object>.Fail(result.Error!));

        var paged = PagedResult<PaymentSummaryDto>.Create(
            result.Value!.Items, result.Value.PageNumber,
            result.Value.PageSize, result.Value.TotalCount);

        return Ok(ApiResponse<PagedResult<PaymentSummaryDto>>.Ok(
            paged, "Payments retrieved successfully"));
    }

    /// <summary>
    /// Returns full detail for a single payment.
    /// Requires: Administrator or Manager role.
    /// </summary>
    /// <param name="id">Payment ID.</param>
    /// <response code="200">Payment detail.</response>
    /// <response code="404">Payment not found.</response>
    [HttpGet("{id:guid}")]
    [Authorize(Policy = AdminPolicyNames.Payments.View)]
    [ProducesResponseType(typeof(ApiResponse<PaymentDetailDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiResponse<object>), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetPayment(Guid id, CancellationToken cancellationToken)
    {
        LogGettingPayment(id);

        var result = await _mediator.Send(new GetPaymentByIdQuery(id), cancellationToken);
        if (!result.IsSuccess)
        {
            if (result.Error!.Contains("not found", StringComparison.OrdinalIgnoreCase))
                return NotFound(ApiResponse<object>.Fail(result.Error!));

            return BadRequest(ApiResponse<object>.Fail(result.Error!));
        }

        return Ok(ApiResponse<PaymentDetailDto>.Ok(result.Value!, "Payment retrieved successfully"));
    }

    // ── Commands ──────────────────────────────────────────────────────────────

    /// <summary>
    /// Initiates a full or partial refund for a captured payment.
    /// Requires: Administrator role.
    /// </summary>
    /// <param name="id">Payment ID to refund.</param>
    /// <param name="request">Refund amount (null for full) and reason.</param>
    /// <response code="200">Refund initiated.</response>
    /// <response code="400">Payment not in Captured status or validation error.</response>
    /// <response code="404">Payment not found.</response>
    [HttpPost("{id:guid}/refund")]
    [Authorize(Policy = AdminPolicyNames.Payments.Refund)]
    [ProducesResponseType(typeof(ApiResponse<PaymentDetailDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiResponse<object>), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ApiResponse<object>), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Refund(
        Guid id,
        [FromBody] AdminRefundRequest request,
        CancellationToken cancellationToken)
    {
        LogInitiatingRefund(id, request.Amount);

        var command = new InitiateRefundCommand(id, request.Amount, request.Reason, request.SecondaryApproverId);
        var result = await _mediator.Send(command, cancellationToken);
        if (!result.IsSuccess)
        {
            if (result.Error!.Contains("not found", StringComparison.OrdinalIgnoreCase))
                return NotFound(ApiResponse<object>.Fail(result.Error!));

            return BadRequest(ApiResponse<object>.Fail(result.Error!));
        }

        LogRefundInitiated(id);
        return Ok(ApiResponse<PaymentDetailDto>.Ok(result.Value!, "Refund initiated successfully"));
    }

    /// <summary>
    /// Manually reconciles a payment record.
    /// Requires: Administrator role.
    /// </summary>
    /// <param name="id">Payment ID to reconcile.</param>
    /// <param name="request">Target reconciliation status and admin notes.</param>
    /// <response code="200">Payment reconciled.</response>
    /// <response code="400">Validation error.</response>
    /// <response code="404">Payment not found.</response>
    [HttpPost("{id:guid}/reconcile")]
    [Authorize(Policy = AdminPolicyNames.Payments.Reconcile)]
    [ProducesResponseType(typeof(ApiResponse<PaymentDetailDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiResponse<object>), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ApiResponse<object>), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Reconcile(
        Guid id,
        [FromBody] AdminReconcileRequest request,
        CancellationToken cancellationToken)
    {
        LogReconcilingPayment(id, request.Status);

        var command = new ReconcilePaymentCommand(id, request.Status, request.Notes);
        var result = await _mediator.Send(command, cancellationToken);

        if (!result.IsSuccess)
        {
            if (result.Error!.Contains("not found", StringComparison.OrdinalIgnoreCase))
                return NotFound(ApiResponse<object>.Fail(result.Error!));

            return BadRequest(ApiResponse<object>.Fail(result.Error!));
        }

        var detail = await _mediator.Send(new GetPaymentByIdQuery(id), cancellationToken);
        if (!detail.IsSuccess)
        {
            return Ok(ApiResponse<object>.Ok(
                new { id = result.Value }, "Payment reconciled successfully"));
        }

        return Ok(ApiResponse<PaymentDetailDto>.Ok(
            detail.Value!, "Payment reconciled successfully"));
    }

    // ── Refund Lookups (Phase 03 §20.2 A6, A7) ─────────────────────────────────

    /// <summary>
    /// Returns a paginated list of refunds across all payments. Phase 03 §20.2 (A6).
    /// Requires <see cref="AdminPolicyNames.Payments.View"/>.
    /// </summary>
    [HttpGet("refunds")]
    [Authorize(Policy = AdminPolicyNames.Payments.View)]
    [ProducesResponseType(typeof(ApiResponse<PagedResult<RefundDto>>), StatusCodes.Status200OK)]
    public async Task<IActionResult> ListRefunds(
        [FromQuery] RefundStatus? status = null,
        [FromQuery] DateTime? initiatedFrom = null,
        [FromQuery] DateTime? initiatedTo = null,
        [FromQuery] int pageNumber = 1,
        [FromQuery] int pageSize = 25,
        CancellationToken cancellationToken = default)
    {
        pageNumber = Math.Max(1, pageNumber);
        pageSize = Math.Clamp(pageSize, 1, 100);

        var result = await _mediator.Send(
            new ListRefundsQuery(status, initiatedFrom, initiatedTo, pageNumber, pageSize),
            cancellationToken);
        if (!result.IsSuccess)
            return BadRequest(ApiResponse<object>.Fail(result.Error!));

        var paged = PagedResult<RefundDto>.Create(
            result.Value!.Items, result.Value.PageNumber,
            result.Value.PageSize, result.Value.TotalCount);

        return Ok(ApiResponse<PagedResult<RefundDto>>.Ok(paged, "Refunds retrieved successfully"));
    }

    /// <summary>
    /// Returns full detail for a single refund. Phase 03 §20.2 (A7).
    /// Requires <see cref="AdminPolicyNames.Payments.View"/>.
    /// </summary>
    [HttpGet("refunds/{refundId:guid}")]
    [Authorize(Policy = AdminPolicyNames.Payments.View)]
    [ProducesResponseType(typeof(ApiResponse<RefundDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiResponse<object>), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetRefund(Guid refundId, CancellationToken cancellationToken)
    {
        var result = await _mediator.Send(new GetRefundByIdQuery(refundId), cancellationToken);
        if (!result.IsSuccess)
        {
            if (result.Error!.Contains("not found", StringComparison.OrdinalIgnoreCase))
                return NotFound(ApiResponse<object>.Fail(result.Error!));
            return BadRequest(ApiResponse<object>.Fail(result.Error!));
        }
        return Ok(ApiResponse<RefundDto>.Ok(result.Value!, "Refund retrieved successfully"));
    }

    /// <summary>
    /// Returns the refund history for a single payment. Phase 03 §22.5 (admin parity with B6).
    /// Requires <see cref="AdminPolicyNames.Payments.View"/>.
    /// </summary>
    [HttpGet("{paymentId:guid}/refunds")]
    [Authorize(Policy = AdminPolicyNames.Payments.View)]
    [ProducesResponseType(typeof(ApiResponse<List<RefundDto>>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiResponse<object>), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> ListPaymentRefunds(Guid paymentId, CancellationToken cancellationToken)
    {
        var result = await _mediator.Send(new GetPaymentRefundsQuery(paymentId), cancellationToken);
        if (!result.IsSuccess)
        {
            if (result.Error!.Contains("not found", StringComparison.OrdinalIgnoreCase))
                return NotFound(ApiResponse<object>.Fail(result.Error!));
            return BadRequest(ApiResponse<object>.Fail(result.Error!));
        }
        return Ok(ApiResponse<List<RefundDto>>.Ok(result.Value!.ToList(), "Refunds retrieved successfully"));
    }

    #region Logging

    [LoggerMessage(Level = LogLevel.Information,
        Message = "Admin listing payments — page {Page}, size {Size}, status {Status}, loanId {LoanId}")]
    private partial void LogListingPayments(int page, int size, PaymentStatus? status, Guid? loanId);

    [LoggerMessage(Level = LogLevel.Information, Message = "Admin getting payment detail for {PaymentId}")]
    private partial void LogGettingPayment(Guid paymentId);

    [LoggerMessage(Level = LogLevel.Information,
        Message = "Admin initiating refund for payment {PaymentId}, amount {Amount}")]
    private partial void LogInitiatingRefund(Guid paymentId, decimal? amount);

    [LoggerMessage(Level = LogLevel.Information, Message = "Refund initiated for payment {PaymentId}")]
    private partial void LogRefundInitiated(Guid paymentId);

    [LoggerMessage(Level = LogLevel.Information,
        Message = "Admin reconciling payment {PaymentId} to status {Status}")]
    private partial void LogReconcilingPayment(Guid paymentId, ReconciliationStatus status);

    #endregion
}
