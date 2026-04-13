using VelocityCredit.Contracts.Common;
using VelocityCredit.Contracts.Payments;
using VelocityCredit.Domain.Enums;

namespace VelocityCredit.ApiClient.Services;

/// <summary>
/// API client interface for payment operations including EMI payments,
/// foreclosure, disbursement status, and auto-debit mandate management.
/// </summary>
public interface IPaymentsApiClient
{
    /// <summary>
    /// Creates a Razorpay order for an EMI payment.
    /// </summary>
    Task<ApiResponse<PaymentOrderDto>> CreatePaymentOrderAsync(
        Guid loanId,
        Guid emiId,
        decimal amount,
        CancellationToken ct = default);

    /// <summary>
    /// Verifies a Razorpay payment signature after client-side checkout.
    /// </summary>
    Task<ApiResponse<PaymentVerificationDto>> VerifyPaymentAsync(
        string razorpayOrderId,
        string razorpayPaymentId,
        string razorpaySignature,
        CancellationToken ct = default);

    /// <summary>
    /// Gets a paginated list of payments, optionally filtered by loan and status.
    /// </summary>
    Task<ApiResponse<PagedResult<PaymentSummaryDto>>> GetPaymentHistoryAsync(
        Guid? loanId = null,
        PaymentStatus? status = null,
        int pageNumber = 1,
        int pageSize = 20,
        CancellationToken ct = default);

    /// <summary>
    /// Gets the full detail of a single payment.
    /// </summary>
    Task<ApiResponse<PaymentDetailDto>> GetPaymentAsync(
        Guid paymentId,
        CancellationToken ct = default);

    /// <summary>
    /// Gets receipt data for a captured payment, suitable for PDF generation.
    /// </summary>
    Task<ApiResponse<PaymentReceiptDto>> GetPaymentReceiptAsync(
        Guid paymentId,
        CancellationToken ct = default);

    /// <summary>
    /// Gets the disbursement transfer status for a loan.
    /// </summary>
    Task<ApiResponse<DisbursementTransferDto>> GetDisbursementStatusAsync(
        Guid loanId,
        CancellationToken ct = default);

    /// <summary>
    /// Gets the auto-debit mandate status for a loan.
    /// </summary>
    Task<ApiResponse<AutoDebitMandateDto>> GetAutoDebitStatusAsync(
        Guid loanId,
        CancellationToken ct = default);

    /// <summary>
    /// Sets up an auto-debit mandate for a loan via Razorpay subscriptions.
    /// </summary>
    Task<ApiResponse<AutoDebitSetupDto>> SetupAutoDebitAsync(
        Guid loanId,
        CancellationToken ct = default);

    /// <summary>
    /// Cancels an active auto-debit mandate.
    /// </summary>
    Task<ApiResponse<bool>> CancelAutoDebitAsync(
        Guid mandateId,
        CancellationToken ct = default);

    /// <summary>
    /// Creates a Razorpay order for loan foreclosure.
    /// </summary>
    Task<ApiResponse<PaymentOrderDto>> CreateForeclosureOrderAsync(
        Guid loanId,
        decimal amount,
        CancellationToken ct = default);

    /// <summary>
    /// Completes a foreclosure payment after Razorpay checkout.
    /// </summary>
    Task<ApiResponse<PaymentDetailDto>> CompleteForeclosureAsync(
        Guid loanId,
        string razorpayPaymentId,
        string razorpaySignature,
        CancellationToken ct = default);
}
