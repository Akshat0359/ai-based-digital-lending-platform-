using Microsoft.AspNetCore.Components;
using MudBlazor;
using VelocityCredit.ApiClient.Services;
using VelocityCredit.Contracts.Payments;
using VelocityCredit.Domain.Enums;

namespace VelocityCredit.Ui.Pages;

/// <summary>
/// Borrower-facing auto-debit status &amp; charge history.
/// Phase 03 §22.4. Route: /my-loans/{LoanId}/auto-debit/status.
/// </summary>
public partial class AutoDebitStatus : ComponentBase
{
    private AutoDebitMandateDto? mandate;
    private List<AutoDebitChargeDto> charges = new();
    private bool isLoading = true;
    private string? errorMessage;

    private readonly List<BreadcrumbItem> breadcrumbs = new();

    [Parameter] public Guid LoanId { get; set; }
    [Inject] public IPaymentsApiClient PaymentsApiClient { get; set; } = default!;
    [Inject] public NavigationManager Navigation { get; set; } = default!;

    protected override async Task OnInitializedAsync()
    {
        breadcrumbs.Add(new BreadcrumbItem("My Loans", "/my-loans"));
        breadcrumbs.Add(new BreadcrumbItem("Loan", $"/my-loans/{LoanId}"));
        breadcrumbs.Add(new BreadcrumbItem("Auto-Debit Status", null, disabled: true));
        await LoadAsync();
    }

    private async Task LoadAsync()
    {
        isLoading = true;
        errorMessage = null;
        try
        {
            var mandateTask = PaymentsApiClient.GetAutoDebitStatusAsync(LoanId);
            var chargesTask = PaymentsApiClient.GetAutoDebitChargesAsync(LoanId, 1, 50);
            await Task.WhenAll(mandateTask, chargesTask);

            var mandateResp = await mandateTask;
            if (mandateResp.Success) mandate = mandateResp.Data;

            var chargesResp = await chargesTask;
            if (chargesResp.Success && chargesResp.Data is not null)
                charges = chargesResp.Data.Items?.ToList() ?? new();
            else if (!chargesResp.Success)
                errorMessage = chargesResp.Message ?? "Failed to load charge history.";
        }
        catch (Exception ex) { errorMessage = ex.Message; }
        finally { isLoading = false; }
    }

    private static Color StatusColor(MandateStatus s) => s switch
    {
        MandateStatus.Active => Color.Success,
        MandateStatus.Authenticated => Color.Info,
        MandateStatus.Created => Color.Warning,
        MandateStatus.Paused => Color.Warning,
        MandateStatus.Cancelled => Color.Default,
        MandateStatus.Expired => Color.Default,
        _ => Color.Default,
    };

    private static Color PaymentStatusColor(PaymentStatus s) => s switch
    {
        PaymentStatus.Captured => Color.Success,
        PaymentStatus.Failed => Color.Error,
        PaymentStatus.Refunded => Color.Warning,
        PaymentStatus.PartiallyRefunded => Color.Warning,
        PaymentStatus.Processing => Color.Info,
        _ => Color.Default,
    };
}
