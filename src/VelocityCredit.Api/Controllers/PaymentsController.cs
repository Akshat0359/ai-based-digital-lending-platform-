using System.Text;
using VelocityCredit.Api.Authorization;
using VelocityCredit.Application.Common;
using VelocityCredit.Application.Payments.Commands;
using VelocityCredit.Application.Payments.Queries;
using VelocityCredit.Contracts.Common;
using VelocityCredit.Contracts.Payments;
using VelocityCredit.Domain.Enums;
using Asp.Versioning;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace VelocityCredit.Api.Controllers;

/// <summary>
/// Payment endpoints for EMI payments, foreclosure, Razorpay webhooks, and payment history.
/// All endpoints except the webhook require authentication; ownership is enforced in the CQRS handlers.
/// </summary>
[ApiController]
[Route("api/v{version:apiVersion}/payments")]
[ApiVersion("1.0")]
[Authorize(Policy = PolicyNames.Payments.ManageOwn)]
[Produces("application/json")]
public partial class PaymentsController : ControllerBase
{
    private readonly IMediator _mediator;
    private readonly ILogger<PaymentsController> _logger;

    public PaymentsController(IMediator mediator, ILogger<PaymentsController> logger)
    {
        _mediator = mediator;
        _logger = logger;
    }

    /// <summary>
    /// Creates a Razorpay order for an EMI payment.
    /// </summary>
    /// <response code="200">Payment order created.</response>
    /// <response code="400">Validation or business-rule failure.</response>
    [HttpPost("create-order")]
    [ProducesResponseType(typeof(ApiResponse<PaymentOrderDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiResponse<object>), StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> CreateOrder(
        [FromBody] CreatePaymentOrderRequest request,
        CancellationToken cancellationToken)
    {
        LogCreatingOrder(request.LoanId, request.EmiId, request.Amount);

        var command = new CreatePaymentOrderCommand(request.LoanId, request.EmiId, request.Amount);
        var result = await _mediator.Send(command, cancellationToken);

        return ToActionResult(result, "Payment order created");
    }

    /// <summary>
    /// Verifies a Razorpay payment signature after client-side checkout.
    /// </summary>
    /// <response code="200">Verification result.</response>
    /// <response code="400">Invalid signature or payment not found.</response>
    [HttpPost("verify")]
    [ProducesResponseType(typeof(ApiResponse<PaymentVerificationDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiResponse<object>), StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> Verify(
        [FromBody] VerifyPaymentRequest request,
        CancellationToken cancellationToken)
    {
        LogVerifyingPayment(request.RazorpayOrderId);

        var command = new VerifyPaymentCommand(
            request.RazorpayOrderId,
            request.RazorpayPaymentId,
            request.RazorpaySignature);
        var result = await _mediator.Send(command, cancellationToken);

        return ToActionResult(result, "Payment verified");
    }

    /// <summary>
    /// Receives and processes Razorpay webhook events.
    /// </summary>
    /// <response code="200">Webhook processed.</response>
    /// <response code="400">Invalid signature.</response>
    [HttpPost("webhook")]
    [AllowAnonymous]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> Webhook(CancellationToken cancellationToken)
    {
        var signature = Request.Headers["X-Razorpay-Signature"].ToString();
        if (string.IsNullOrWhiteSpace(signature))
            return BadRequest(ApiResponse<object>.Fail("Missing X-Razorpay-Signature header"));

        using var reader = new StreamReader(Request.Body, Encoding.UTF8);
        var rawBody = await reader.ReadToEndAsync(cancellationToken);

        LogProcessingWebhook();

        var command = new ProcessWebhookCommand(rawBody, signature);
        var result = await _mediator.Send(command, cancellationToken);

        if (result.IsFailure)
            return BadRequest(ApiResponse<object>.Fail(result.Error!));

        return Ok();
    }

    /// <summary>
    /// Returns a paginated list of payments, optionally filtered by loan and status.
    /// </summary>
    /// <param name="loanId">Optional loan ID filter.</param>
    /// <param name="status">Optional payment status filter.</param>
    /// <param name="pageNumber">Page number (1-based, default 1).</param>
    /// <param name="pageSize">Page size (default 20, max 100).</param>
    /// <response code="200">Paged payment history.</response>
    [HttpGet("history")]
    [ProducesResponseType(typeof(ApiResponse<PagedPaymentResult>), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetHistory(
        [FromQuery] Guid? loanId = null,
        [FromQuery] PaymentStatus? status = null,
        [FromQuery] int pageNumber = 1,
        [FromQuery] int pageSize = 20,
        CancellationToken cancellationToken = default)
    {
        pageNumber = Math.Max(1, pageNumber);
        pageSize = Math.Clamp(pageSize, 1, 100);

        LogGettingHistory(loanId, status);

        var query = new GetPaymentHistoryQuery(loanId, status, pageNumber, pageSize);
        var result = await _mediator.Send(query, cancellationToken);

        return ToActionResult(result, "Payment history retrieved");
    }

    /// <summary>
    /// Returns full detail for a single payment.
    /// </summary>
    /// <param name="id">Payment ID.</param>
    /// <response code="200">Payment detail.</response>
    /// <response code="404">Payment not found or access denied.</response>
    [HttpGet("{id:guid}")]
    [ProducesResponseType(typeof(ApiResponse<PaymentDetailDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiResponse<object>), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetPayment(Guid id, CancellationToken cancellationToken)
    {
        LogGettingPayment(id);

        var result = await _mediator.Send(new GetPaymentByIdQuery(id), cancellationToken);

        return ToActionResult(result, "Payment retrieved");
    }

    /// <summary>
    /// Returns receipt data for a captured payment, suitable for PDF generation.
    /// </summary>
    /// <param name="id">Payment ID.</param>
    /// <response code="200">Payment receipt data.</response>
    /// <response code="404">Payment not found or access denied.</response>
    [HttpGet("{id:guid}/receipt")]
    [ProducesResponseType(typeof(ApiResponse<PaymentReceiptDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiResponse<object>), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetReceipt(Guid id, CancellationToken cancellationToken)
    {
        LogGettingReceipt(id);

        var result = await _mediator.Send(new GetPaymentReceiptQuery(id), cancellationToken);

        return ToActionResult(result, "Payment receipt retrieved");
    }

    /// <summary>
    /// Creates a Razorpay order for loan foreclosure.
    /// </summary>
    /// <response code="200">Foreclosure payment order created.</response>
    /// <response code="400">Validation or business-rule failure.</response>
    [HttpPost("foreclosure/create-order")]
    [ProducesResponseType(typeof(ApiResponse<PaymentOrderDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiResponse<object>), StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> CreateForeclosureOrder(
        [FromBody] CreateForeclosureOrderRequest request,
        CancellationToken cancellationToken)
    {
        LogCreatingForeclosureOrder(request.LoanId, request.Amount);

        var command = new CreatePaymentOrderCommand(request.LoanId, Guid.Empty, request.Amount);
        var result = await _mediator.Send(command, cancellationToken);

        return ToActionResult(result, "Foreclosure order created");
    }

    /// <summary>
    /// Completes a foreclosure payment after Razorpay checkout.
    /// </summary>
    /// <response code="200">Foreclosure completed.</response>
    /// <response code="400">Verification failure or business-rule violation.</response>
    [HttpPost("foreclosure/complete")]
    [ProducesResponseType(typeof(ApiResponse<PaymentDetailDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiResponse<object>), StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> CompleteForeclosure(
        [FromBody] CompleteForeclosureRequest request,
        CancellationToken cancellationToken)
    {
        LogCompletingForeclosure(request.LoanId);

        var command = new CompleteForeclosurePaymentCommand(
            request.LoanId,
            request.RazorpayPaymentId,
            request.RazorpaySignature);
        var result = await _mediator.Send(command, cancellationToken);

        return ToActionResult(result, "Foreclosure completed");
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
        Message = "Creating payment order for loan {LoanId}, EMI {EmiId}, amount {Amount}")]
    private partial void LogCreatingOrder(Guid loanId, Guid emiId, decimal amount);

    [LoggerMessage(Level = LogLevel.Information,
        Message = "Verifying payment for Razorpay order {RazorpayOrderId}")]
    private partial void LogVerifyingPayment(string razorpayOrderId);

    [LoggerMessage(Level = LogLevel.Information,
        Message = "Processing Razorpay webhook")]
    private partial void LogProcessingWebhook();

    [LoggerMessage(Level = LogLevel.Information,
        Message = "Getting payment history for loan {LoanId}, status {Status}")]
    private partial void LogGettingHistory(Guid? loanId, PaymentStatus? status);

    [LoggerMessage(Level = LogLevel.Information,
        Message = "Getting payment {PaymentId}")]
    private partial void LogGettingPayment(Guid paymentId);

    [LoggerMessage(Level = LogLevel.Information,
        Message = "Getting receipt for payment {PaymentId}")]
    private partial void LogGettingReceipt(Guid paymentId);

    [LoggerMessage(Level = LogLevel.Information,
        Message = "Creating foreclosure order for loan {LoanId}, amount {Amount}")]
    private partial void LogCreatingForeclosureOrder(Guid loanId, decimal amount);

    [LoggerMessage(Level = LogLevel.Information,
        Message = "Completing foreclosure for loan {LoanId}")]
    private partial void LogCompletingForeclosure(Guid loanId);

    #endregion
}
