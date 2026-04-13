using Microsoft.AspNetCore.Components;
using MudBlazor;
using VelocityCredit.ApiClient.Services;
using VelocityCredit.Contracts.Payments;
using VelocityCredit.Domain.Enums;

namespace VelocityCredit.Ui.Pages;

/// <summary>
/// Celebratory success page shown after a successful payment.
/// Displays payment details and provides actions for receipt, loan view, and navigation.
/// Route: /payments/success/{PaymentId}
/// </summary>
public partial class PaymentSuccess : ComponentBase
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

    private static Color GetPaymentStatusColor(PaymentStatus status) => status switch
    {
        PaymentStatus.Captured => Color.Success,
        PaymentStatus.Processing => Color.Info,
        PaymentStatus.Failed => Color.Error,
        PaymentStatus.Refunded => Color.Warning,
        PaymentStatus.Initiated => Color.Default,
        _ => Color.Default
    };
}
