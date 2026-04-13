using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Web;
using MudBlazor;
using VelocityCredit.ApiClient.Services;
using VelocityCredit.Contracts.Payments;
using VelocityCredit.Domain.Enums;

namespace VelocityCredit.Ui.Pages;

/// <summary>
/// Data-rich payment history page with server-side pagination and status filtering.
/// Route: /payments/history
/// </summary>
public partial class PaymentHistory : ComponentBase
{
    private List<PaymentSummaryDto> payments = [];
    private bool isLoading = true;
    private string? errorMessage;

    // Pagination state
    private int pageNumber = 1;
    private int pageSize = 20;
    private int totalCount;
    private int totalPages;
    private readonly int[] pageSizeOptions = [10, 20, 50];

    // Filter state
    private PaymentStatus? selectedStatus;
    private string? searchLoanNumber;

    /// <summary>Gets or sets the payments API client.</summary>
    [Inject]
    public IPaymentsApiClient PaymentsApiClient { get; set; } = default!;

    /// <summary>Gets or sets the navigation manager.</summary>
    [Inject]
    public NavigationManager Navigation { get; set; } = default!;

    /// <inheritdoc/>
    protected override async Task OnInitializedAsync()
    {
        await LoadPaymentsAsync();
    }

    private async Task LoadPaymentsAsync()
    {
        isLoading = true;
        errorMessage = null;

        try
        {
            var response = await PaymentsApiClient.GetPaymentHistoryAsync(
                loanId: null,
                pageNumber: pageNumber,
                pageSize: pageSize);

            if (response.Success && response.Data is not null)
            {
                var result = response.Data;

                payments = FilterPayments(result.Items);
                totalCount = selectedStatus.HasValue
                    ? payments.Count
                    : result.TotalCount;
                totalPages = selectedStatus.HasValue
                    ? 1
                    : result.TotalPages;
            }
            else
            {
                errorMessage = response.Message ?? "Failed to load payment history.";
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

    /// <summary>Applies client-side filters to the loaded payments.</summary>
    private List<PaymentSummaryDto> FilterPayments(IEnumerable<PaymentSummaryDto> items)
    {
        var filtered = items.AsEnumerable();

        if (selectedStatus.HasValue)
        {
            filtered = filtered.Where(p => p.Status == selectedStatus.Value);
        }

        if (!string.IsNullOrWhiteSpace(searchLoanNumber))
        {
            filtered = filtered.Where(p =>
                p.LoanNumber.Contains(searchLoanNumber.Trim(), StringComparison.OrdinalIgnoreCase));
        }

        return [.. filtered];
    }

    private async Task OnStatusFilterChanged(PaymentStatus? status)
    {
        selectedStatus = status;
        pageNumber = 1;
        await LoadPaymentsAsync();
    }

    private async Task ApplyFiltersAsync()
    {
        pageNumber = 1;
        await LoadPaymentsAsync();
    }

    private async Task OnSearchKeyDown(KeyboardEventArgs args)
    {
        if (args.Key == "Enter")
        {
            await ApplyFiltersAsync();
        }
    }

    private async Task OnPageChangedAsync(int page)
    {
        pageNumber = page;
        await LoadPaymentsAsync();
    }

    private void OnRowClicked(TableRowClickEventArgs<PaymentSummaryDto> args)
    {
        if (args.Item is not null)
        {
            NavigateToPayment(args.Item.Id);
        }
    }

    private void NavigateToPayment(Guid paymentId)
    {
        Navigation.NavigateTo($"/payments/success/{paymentId}");
    }

    private void NavigateToReceipt(Guid paymentId)
    {
        Navigation.NavigateTo($"/payments/{paymentId}/receipt");
    }

    /// <summary>
    /// Maps payment status to a semantic color for visual differentiation.
    /// </summary>
    private static Color GetStatusColor(PaymentStatus status) => status switch
    {
        PaymentStatus.Captured => Color.Success,
        PaymentStatus.Failed => Color.Error,
        PaymentStatus.Processing => Color.Warning,
        PaymentStatus.Refunded => Color.Default,
        PaymentStatus.Initiated => Color.Info,
        _ => Color.Default
    };

    /// <summary>
    /// Formats payment type enum values into user-friendly display text.
    /// </summary>
    private static string FormatPaymentType(PaymentType paymentType) => paymentType switch
    {
        PaymentType.EmiPayment => "EMI",
        PaymentType.Foreclosure => "Foreclosure",
        PaymentType.Disbursement => "Disbursement",
        PaymentType.Refund => "Refund",
        _ => paymentType.ToString()
    };
}
