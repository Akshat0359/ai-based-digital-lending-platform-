using Microsoft.AspNetCore.Components;
using VelocityCredit.ApiClient.Services;
using VelocityCredit.Contracts.Payments;

namespace VelocityCredit.Ui.Pages;

/// <summary>
/// Empathetic error page shown when a payment fails.
/// Displays failure details with a user-friendly message and recovery options.
/// Route: /payments/failed/{PaymentId}
/// </summary>
public partial class PaymentFailed : ComponentBase
{
    private PaymentDetailDto? payment;
    private bool isLoading = true;
    private string? errorMessage;

    /// <summary>Gets or sets the payment ID from the route parameter.</summary>
    [Parameter]
    public Guid PaymentId { get; set; }

    /// <summary>Gets or sets the payments API client.</summary>
    [Inject]
    public IPaymentsApiClient PaymentsApiClient { get; set; } = default!;

    /// <summary>Gets or sets the navigation manager.</summary>
    [Inject]
    public NavigationManager Navigation { get; set; } = default!;

    /// <inheritdoc/>
    protected override async Task OnInitializedAsync()
    {
        await LoadPaymentAsync();
    }

    private async Task LoadPaymentAsync()
    {
        isLoading = true;
        errorMessage = null;

        try
        {
            var response = await PaymentsApiClient.GetPaymentAsync(PaymentId);

            if (response.Success && response.Data is not null)
            {
                payment = response.Data;
            }
            else
            {
                errorMessage = response.Message ?? "Failed to load payment details.";
            }
        }
        catch (Exception ex)
        {
            errorMessage = $"An error occurred: {ex.Message}";
        }
        finally
        {
            isLoading = false;
        }
    }

    /// <summary>
    /// Maps raw gateway failure reasons to empathetic, user-friendly messages.
    /// </summary>
    private static string GetUserFriendlyFailureMessage(string? failureReason)
    {
        if (string.IsNullOrWhiteSpace(failureReason))
        {
            return "Something went wrong with the payment. Please try again.";
        }

        var reason = failureReason.Trim();

        return reason.ToUpperInvariant() switch
        {
            _ when reason.Contains("cancelled by user", StringComparison.OrdinalIgnoreCase)
                => "Payment was cancelled. You can try again whenever you're ready.",

            _ when reason.Contains("Payment failed", StringComparison.OrdinalIgnoreCase)
                => "Payment could not be processed. Please try a different payment method.",

            _ when reason.Contains("bank", StringComparison.OrdinalIgnoreCase)
                || reason.Contains("wallet", StringComparison.OrdinalIgnoreCase)
                => "Your bank declined the payment. Please contact your bank or try a different method.",

            _ when reason.Contains("SERVER_ERROR", StringComparison.OrdinalIgnoreCase)
                => "The payment gateway encountered an error. Please try again in a few minutes.",

            _ when reason.Contains("timeout", StringComparison.OrdinalIgnoreCase)
                || reason.Contains("timed out", StringComparison.OrdinalIgnoreCase)
                => "The payment request timed out. Please check your internet connection and try again.",

            _ when reason.Contains("insufficient", StringComparison.OrdinalIgnoreCase)
                => "Insufficient funds in your account. Please try with a different payment method.",

            _ => reason
        };
    }

    private static string FormatPaymentMethod(string? method, string? detail)
    {
        if (string.IsNullOrEmpty(method))
        {
            return "—";
        }

        return string.IsNullOrEmpty(detail)
            ? method
            : $"{method} ({detail})";
    }
}
