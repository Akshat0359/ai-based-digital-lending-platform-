using VelocityCredit.Contracts.Common;
using VelocityCredit.Contracts.Payments;
using VelocityCredit.Domain.Enums;
using Microsoft.Extensions.Logging;

namespace VelocityCredit.ApiClient.Services;

/// <summary>
/// API client for payment operations including EMI payments,
/// foreclosure, disbursement status, and auto-debit mandate management.
/// </summary>
public sealed class PaymentsApiClient : ApiClientServiceBase, IPaymentsApiClient
{
    /// <summary>
    /// Initializes a new instance of the <see cref="PaymentsApiClient"/> class.
    /// </summary>
    public PaymentsApiClient(HttpClient httpClient, ILogger<PaymentsApiClient> logger)
        : base(httpClient, logger)
    {
    }

    /// <inheritdoc/>
    protected override string BasePath => "api/v1/payments";

    /// <inheritdoc/>
    public Task<ApiResponse<PaymentOrderDto>> CreatePaymentOrderAsync(
        Guid loanId,
        Guid emiId,
        decimal amount,
        CancellationToken ct = default)
        => PostAsync<object, PaymentOrderDto>(
            "create-order",
            new { LoanId = loanId, EmiId = emiId, Amount = amount },
            ct);

    /// <inheritdoc/>
    public Task<ApiResponse<PaymentVerificationDto>> VerifyPaymentAsync(
        string razorpayOrderId,
        string razorpayPaymentId,
        string razorpaySignature,
        CancellationToken ct = default)
        => PostAsync<object, PaymentVerificationDto>(
            "verify",
            new
            {
                RazorpayOrderId = razorpayOrderId,
                RazorpayPaymentId = razorpayPaymentId,
                RazorpaySignature = razorpaySignature
            },
            ct);

    /// <inheritdoc/>
    public Task<ApiResponse<PagedResult<PaymentSummaryDto>>> GetPaymentHistoryAsync(
        Guid? loanId = null,
        PaymentStatus? status = null,
        int pageNumber = 1,
        int pageSize = 20,
        CancellationToken ct = default)
    {
        var query = $"history?pageNumber={pageNumber}&pageSize={pageSize}";
        if (loanId.HasValue)
        {
            query += $"&loanId={loanId.Value}";
        }

        if (status.HasValue)
        {
            query += $"&status={status.Value}";
        }

        return GetAsync<PagedResult<PaymentSummaryDto>>(query, ct);
    }

    /// <inheritdoc/>
    public Task<ApiResponse<PaymentDetailDto>> GetPaymentAsync(
        Guid paymentId,
        CancellationToken ct = default)
        => GetAsync<PaymentDetailDto>($"{paymentId}", ct);

    /// <inheritdoc/>
    public Task<ApiResponse<PaymentReceiptDto>> GetPaymentReceiptAsync(
        Guid paymentId,
        CancellationToken ct = default)
        => GetAsync<PaymentReceiptDto>($"{paymentId}/receipt", ct);

    /// <inheritdoc/>
    public Task<ApiResponse<DisbursementTransferDto>> GetDisbursementStatusAsync(
        Guid loanId,
        CancellationToken ct = default)
        => GetAsync<DisbursementTransferDto>($"disbursements/by-loan/{loanId}", ct);

    /// <inheritdoc/>
    public Task<ApiResponse<AutoDebitMandateDto>> GetAutoDebitStatusAsync(
        Guid loanId,
        CancellationToken ct = default)
        => GetAsync<AutoDebitMandateDto>($"auto-debit/{loanId}", ct);

    /// <inheritdoc/>
    public Task<ApiResponse<AutoDebitSetupDto>> SetupAutoDebitAsync(
        Guid loanId,
        CancellationToken ct = default)
        => PostAsync<object, AutoDebitSetupDto>(
            $"auto-debit/{loanId}/setup",
            new { LoanId = loanId },
            ct);

    /// <inheritdoc/>
    public Task<ApiResponse<bool>> CancelAutoDebitAsync(
        Guid mandateId,
        CancellationToken ct = default)
        => DeleteAsync($"auto-debit/{mandateId}", ct);

    /// <inheritdoc/>
    public Task<ApiResponse<AutoDebitSetupDto>> ResumeAutoDebitSetupAsync(
        Guid loanId,
        CancellationToken ct = default)
        => PostAsync<object, AutoDebitSetupDto>(
            $"auto-debit/{loanId}/resume-setup", new { }, ct);

    /// <inheritdoc/>
    public Task<ApiResponse<bool>> PauseAutoDebitAsync(
        Guid mandateId,
        string? reason = null,
        CancellationToken ct = default)
        => PostAsync<PauseAutoDebitRequest, bool>(
            $"auto-debit/{mandateId}/pause",
            new PauseAutoDebitRequest { Reason = reason },
            ct);

    /// <inheritdoc/>
    public Task<ApiResponse<bool>> ResumeAutoDebitAsync(
        Guid mandateId,
        CancellationToken ct = default)
        => PostAsync<object, bool>($"auto-debit/{mandateId}/resume", new { }, ct);

    /// <inheritdoc/>
    public Task<ApiResponse<PagedResult<AutoDebitChargeDto>>> GetAutoDebitChargesAsync(
        Guid loanId,
        int pageNumber = 1,
        int pageSize = 20,
        CancellationToken ct = default)
        => GetAsync<PagedResult<AutoDebitChargeDto>>(
            $"auto-debit/{loanId}/charges?pageNumber={pageNumber}&pageSize={pageSize}", ct);

    /// <inheritdoc/>
    public Task<ApiResponse<List<RefundDto>>> GetPaymentRefundsAsync(
        Guid paymentId,
        CancellationToken ct = default)
        => GetAsync<List<RefundDto>>($"{paymentId}/refunds", ct);

    /// <inheritdoc/>
    public Task<ApiResponse<PaymentOrderDto>> CreateForeclosureOrderAsync(
        Guid loanId,
        decimal amount,
        CancellationToken ct = default)
        => PostAsync<object, PaymentOrderDto>(
            "foreclosure/create-order",
            new { LoanId = loanId, Amount = amount },
            ct);

    /// <inheritdoc/>
    public Task<ApiResponse<PaymentDetailDto>> CompleteForeclosureAsync(
        Guid loanId,
        string razorpayPaymentId,
        string razorpaySignature,
        CancellationToken ct = default)
        => PostAsync<object, PaymentDetailDto>(
            "foreclosure/complete",
            new
            {
                LoanId = loanId,
                RazorpayPaymentId = razorpayPaymentId,
                RazorpaySignature = razorpaySignature
            },
            ct);
}
