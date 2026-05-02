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
    /// <response code="413">Webhook body exceeds the configured cap (Razorpay:MaxWebhookBodyBytes).</response>
    [HttpPost("webhook")]
    [AllowAnonymous]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status413PayloadTooLarge)]
    public async Task<IActionResult> Webhook(
        [FromServices] Microsoft.Extensions.Options.IOptionsMonitor<VelocityCredit.Infrastructure.Options.RazorpayOptions> razorpayOptions,
        CancellationToken cancellationToken)
    {
        var signature = Request.Headers["X-Razorpay-Signature"].ToString();
        if (string.IsNullOrWhiteSpace(signature))
            return BadRequest(ApiResponse<object>.Fail("Missing X-Razorpay-Signature header"));

        var maxBytes = razorpayOptions.CurrentValue.MaxWebhookBodyBytes;

        // §27.2 — reject oversize payloads with 413 *before* HMAC verification
        // to mitigate body-tampering DoS. Trust the Content-Length header for
        // the cheap rejection path; fall back to a bounded read so a missing
        // / lying header cannot bypass the cap.
        if (Request.ContentLength is { } cl && cl > maxBytes)
        {
            LogWebhookPayloadTooLarge(cl, maxBytes);
            return StatusCode(StatusCodes.Status413PayloadTooLarge,
                ApiResponse<object>.Fail($"Webhook body exceeds the {maxBytes}-byte limit."));
        }

        string rawBody;
        try
        {
            rawBody = await ReadBoundedBodyAsync(Request.Body, maxBytes, cancellationToken);
        }
        catch (BadHttpRequestException) // ASP.NET Core 8 throws this when MaxRequestBodySize trips
        {
            LogWebhookPayloadTooLarge(Request.ContentLength ?? -1, maxBytes);
            return StatusCode(StatusCodes.Status413PayloadTooLarge,
                ApiResponse<object>.Fail($"Webhook body exceeds the {maxBytes}-byte limit."));
        }
        catch (InvalidOperationException ex) when (ex.Message.Contains("exceeds", StringComparison.OrdinalIgnoreCase))
        {
            LogWebhookPayloadTooLarge(Request.ContentLength ?? -1, maxBytes);
            return StatusCode(StatusCodes.Status413PayloadTooLarge,
                ApiResponse<object>.Fail($"Webhook body exceeds the {maxBytes}-byte limit."));
        }

        LogProcessingWebhook();

        var command = new ProcessWebhookCommand(
            rawBody,
            signature,
            HttpContext.Connection.RemoteIpAddress?.ToString());
        var result = await _mediator.Send(command, cancellationToken);

        if (result.IsFailure)
            return BadRequest(ApiResponse<object>.Fail(result.Error!));

        return Ok();
    }

    /// <summary>
    /// Reads <paramref name="body"/> up to <paramref name="maxBytes"/> + 1 and
    /// throws <see cref="InvalidOperationException"/> if the body is larger.
    /// Used in place of <see cref="StreamReader.ReadToEndAsync(CancellationToken)"/>
    /// to enforce the §27.2 64 KB cap with a hard-bounded buffer.
    /// </summary>
    private static async Task<string> ReadBoundedBodyAsync(
        Stream body, int maxBytes, CancellationToken ct)
    {
        // +1 sentinel byte lets us detect "exactly maxBytes+1" overflows.
        var buffer = new byte[maxBytes + 1];
        var totalRead = 0;
        while (totalRead < buffer.Length)
        {
            var read = await body.ReadAsync(
                buffer.AsMemory(totalRead, buffer.Length - totalRead), ct);
            if (read == 0) break;
            totalRead += read;
        }
        if (totalRead > maxBytes)
            throw new InvalidOperationException(
                $"Webhook body exceeds the {maxBytes}-byte limit.");
        return Encoding.UTF8.GetString(buffer, 0, totalRead);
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

        var command = new CreateForeclosureOrderCommand(request.LoanId, request.Amount);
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

    // ──────────────────────────────────────────────────────────────────
    //  Disbursement Status
    // ──────────────────────────────────────────────────────────────────

    /// <summary>
    /// Returns the disbursement transfer status for the current user's loan.
    /// </summary>
    /// <param name="loanId">Loan ID.</param>
    /// <response code="200">Disbursement transfer details.</response>
    /// <response code="404">Disbursement not found or access denied.</response>
    [HttpGet("disbursements/by-loan/{loanId:guid}")]
    [ProducesResponseType(typeof(ApiResponse<DisbursementTransferDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiResponse<object>), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetDisbursementStatus(Guid loanId, CancellationToken cancellationToken)
    {
        LogGettingDisbursementStatus(loanId);

        var result = await _mediator.Send(new GetDisbursementStatusQuery(loanId), cancellationToken);

        return ToActionResult(result, "Disbursement status retrieved");
    }

    // ──────────────────────────────────────────────────────────────────
    //  Auto-Debit Mandate
    // ──────────────────────────────────────────────────────────────────

    /// <summary>
    /// Returns the auto-debit mandate status for a loan.
    /// </summary>
    /// <param name="loanId">Loan ID.</param>
    /// <response code="200">Mandate details.</response>
    /// <response code="404">No mandate found for the loan.</response>
    [HttpGet("auto-debit/{loanId:guid}")]
    [ProducesResponseType(typeof(ApiResponse<AutoDebitMandateDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiResponse<object>), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetAutoDebitStatus(Guid loanId, CancellationToken cancellationToken)
    {
        LogGettingAutoDebitStatus(loanId);

        var result = await _mediator.Send(new GetAutoDebitStatusQuery(loanId), cancellationToken);

        return ToActionResult(result, "Auto-debit status retrieved");
    }

    /// <summary>
    /// Sets up an auto-debit mandate for a loan.
    /// </summary>
    /// <param name="loanId">Loan ID.</param>
    /// <response code="200">Mandate setup initiated.</response>
    /// <response code="400">Validation failure or existing active mandate.</response>
    [HttpPost("auto-debit/{loanId:guid}/setup")]
    [ProducesResponseType(typeof(ApiResponse<AutoDebitSetupDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiResponse<object>), StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> SetupAutoDebit(Guid loanId, CancellationToken cancellationToken)
    {
        LogSettingUpAutoDebit(loanId);

        var result = await _mediator.Send(new SetupAutoDebitCommand(loanId), cancellationToken);

        return ToActionResult(result, "Auto-debit setup initiated");
    }

    /// <summary>
    /// Cancels an active auto-debit mandate.
    /// </summary>
    /// <param name="mandateId">Mandate ID to cancel.</param>
    /// <response code="200">Mandate cancelled.</response>
    /// <response code="400">Mandate not in active state.</response>
    /// <response code="404">Mandate not found or access denied.</response>
    [HttpDelete("auto-debit/{mandateId:guid}")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiResponse<object>), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ApiResponse<object>), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> CancelAutoDebit(Guid mandateId, CancellationToken cancellationToken)
    {
        LogCancellingAutoDebit(mandateId);

        var result = await _mediator.Send(new CancelAutoDebitCommand(mandateId), cancellationToken);

        if (result.IsFailure)
        {
            if (result.Error!.Contains("not found", StringComparison.OrdinalIgnoreCase))
                return NotFound(ApiResponse<object>.Fail(result.Error!));
            return BadRequest(ApiResponse<object>.Fail(result.Error!));
        }

        return Ok(ApiResponse<bool>.Ok(true, "Auto-debit mandate cancelled"));
    }

    /// <summary>
    /// Re-fetches the Razorpay hosted authorisation URL for an in-flight
    /// auto-debit setup so the borrower can resume an abandoned flow without
    /// creating a duplicate Razorpay subscription. Phase 03 §22.2 (B2).
    /// </summary>
    /// <response code="200">Existing setup URL returned.</response>
    /// <response code="400">No in-flight setup, or business-rule failure.</response>
    [HttpPost("auto-debit/{loanId:guid}/resume-setup")]
    [ProducesResponseType(typeof(ApiResponse<AutoDebitSetupDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiResponse<object>), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ApiResponse<object>), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> ResumeAutoDebitSetup(Guid loanId, CancellationToken cancellationToken)
    {
        LogResumingAutoDebitSetup(loanId);
        var result = await _mediator.Send(new ResumeAutoDebitSetupCommand(loanId), cancellationToken);
        return ToActionResult(result, "Auto-debit setup resumed");
    }

    /// <summary>
    /// Pauses an active auto-debit mandate (borrower-initiated). Phase 03 §22.2 (B3).
    /// </summary>
    [HttpPost("auto-debit/{mandateId:guid}/pause")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiResponse<object>), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ApiResponse<object>), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> PauseAutoDebit(
        Guid mandateId,
        [FromBody] PauseAutoDebitRequest? request,
        CancellationToken cancellationToken)
    {
        LogPausingAutoDebit(mandateId);
        var result = await _mediator.Send(
            new PauseAutoDebitCommand(mandateId, request?.Reason), cancellationToken);

        if (result.IsFailure)
        {
            if (result.Error!.Contains("not found", StringComparison.OrdinalIgnoreCase))
                return NotFound(ApiResponse<object>.Fail(result.Error!));
            return BadRequest(ApiResponse<object>.Fail(result.Error!));
        }

        return Ok(ApiResponse<bool>.Ok(true, "Auto-debit mandate paused"));
    }

    /// <summary>
    /// Resumes a paused auto-debit mandate (borrower-initiated). Phase 03 §22.2 (B4).
    /// </summary>
    [HttpPost("auto-debit/{mandateId:guid}/resume")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiResponse<object>), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ApiResponse<object>), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> ResumeAutoDebit(
        Guid mandateId,
        CancellationToken cancellationToken)
    {
        LogResumingAutoDebit(mandateId);
        var result = await _mediator.Send(new ResumeAutoDebitCommand(mandateId), cancellationToken);

        if (result.IsFailure)
        {
            if (result.Error!.Contains("not found", StringComparison.OrdinalIgnoreCase))
                return NotFound(ApiResponse<object>.Fail(result.Error!));
            return BadRequest(ApiResponse<object>.Fail(result.Error!));
        }

        return Ok(ApiResponse<bool>.Ok(true, "Auto-debit mandate resumed"));
    }

    /// <summary>
    /// Returns the paginated auto-debit charge history for a loan. Phase 03 §22.3 (B5).
    /// </summary>
    [HttpGet("auto-debit/{loanId:guid}/charges")]
    [ProducesResponseType(typeof(ApiResponse<PagedResult<AutoDebitChargeDto>>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiResponse<object>), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ApiResponse<object>), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetAutoDebitCharges(
        Guid loanId,
        [FromQuery] int pageNumber = 1,
        [FromQuery] int pageSize = 20,
        CancellationToken cancellationToken = default)
    {
        var result = await _mediator.Send(
            new GetAutoDebitChargesQuery(loanId, pageNumber, pageSize), cancellationToken);

        if (result.IsFailure)
        {
            if (result.Error!.Contains("not found", StringComparison.OrdinalIgnoreCase))
                return NotFound(ApiResponse<object>.Fail(result.Error!));
            return BadRequest(ApiResponse<object>.Fail(result.Error!));
        }

        var paged = new PagedResult<AutoDebitChargeDto>
        {
            Items = result.Value!.Items.ToList(),
            TotalCount = result.Value!.TotalCount,
            PageNumber = result.Value!.PageNumber,
            PageSize = result.Value!.PageSize,
        };
        return Ok(ApiResponse<PagedResult<AutoDebitChargeDto>>.Ok(paged, "Auto-debit charges"));
    }

    /// <summary>
    /// Returns the refund history for a payment. Phase 03 §22.5 (B6).
    /// </summary>
    [HttpGet("{paymentId:guid}/refunds")]
    [ProducesResponseType(typeof(ApiResponse<List<RefundDto>>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiResponse<object>), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetPaymentRefunds(Guid paymentId, CancellationToken cancellationToken)
    {
        var result = await _mediator.Send(new GetPaymentRefundsQuery(paymentId), cancellationToken);

        if (result.IsFailure)
        {
            if (result.Error!.Contains("not found", StringComparison.OrdinalIgnoreCase))
                return NotFound(ApiResponse<object>.Fail(result.Error!));
            return BadRequest(ApiResponse<object>.Fail(result.Error!));
        }

        return Ok(ApiResponse<List<RefundDto>>.Ok(result.Value!.ToList(), "Refunds"));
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

    [LoggerMessage(Level = LogLevel.Warning,
        Message = "Rejected oversized Razorpay webhook (body {ContentLength} bytes > limit {MaxBytes} bytes)")]
    private partial void LogWebhookPayloadTooLarge(long contentLength, int maxBytes);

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

    [LoggerMessage(Level = LogLevel.Information,
        Message = "Getting disbursement status for loan {LoanId}")]
    private partial void LogGettingDisbursementStatus(Guid loanId);

    [LoggerMessage(Level = LogLevel.Information,
        Message = "Getting auto-debit status for loan {LoanId}")]
    private partial void LogGettingAutoDebitStatus(Guid loanId);

    [LoggerMessage(Level = LogLevel.Information,
        Message = "Setting up auto-debit for loan {LoanId}")]
    private partial void LogSettingUpAutoDebit(Guid loanId);

    [LoggerMessage(Level = LogLevel.Information,
        Message = "Cancelling auto-debit mandate {MandateId}")]
    private partial void LogCancellingAutoDebit(Guid mandateId);

    [LoggerMessage(Level = LogLevel.Information,
        Message = "Resuming auto-debit setup for loan {LoanId}")]
    private partial void LogResumingAutoDebitSetup(Guid loanId);

    [LoggerMessage(Level = LogLevel.Information,
        Message = "Pausing auto-debit mandate {MandateId}")]
    private partial void LogPausingAutoDebit(Guid mandateId);

    [LoggerMessage(Level = LogLevel.Information,
        Message = "Resuming auto-debit mandate {MandateId}")]
    private partial void LogResumingAutoDebit(Guid mandateId);

    #endregion
}
