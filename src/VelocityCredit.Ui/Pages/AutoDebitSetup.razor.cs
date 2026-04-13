using Microsoft.AspNetCore.Components;
using MudBlazor;
using VelocityCredit.ApiClient.Services;
using VelocityCredit.Contracts.Payments;
using VelocityCredit.Domain.Enums;

namespace VelocityCredit.Ui.Pages;

/// <summary>
/// Auto-debit mandate setup and management page.
/// Allows users to set up, view, or cancel automatic EMI payments.
/// Route: /my-loans/{LoanId}/auto-debit
/// </summary>
public partial class AutoDebitSetup : ComponentBase
{
    private AutoDebitMandateDto? mandate;
    private bool isLoading = true;
    private bool isProcessing;
    private string? errorMessage;

    private readonly List<BreadcrumbItem> breadcrumbs = [];

    /// <summary>Gets or sets the loan ID from the route parameter.</summary>
    [Parameter]
    public Guid LoanId { get; set; }

    /// <summary>Gets or sets the payments API client.</summary>
    [Inject]
    public IPaymentsApiClient PaymentsApiClient { get; set; } = default!;

    /// <summary>Gets or sets the navigation manager.</summary>
    [Inject]
    public NavigationManager Navigation { get; set; } = default!;

    /// <summary>Gets or sets the MudBlazor dialog service.</summary>
    [Inject]
    public IDialogService DialogService { get; set; } = default!;

    /// <inheritdoc/>
    protected override async Task OnInitializedAsync()
    {
        InitializeBreadcrumbs();
        await LoadMandateStatusAsync();
    }

    private void InitializeBreadcrumbs()
    {
        breadcrumbs.Add(new BreadcrumbItem("My Loans", "/my-loans"));
        breadcrumbs.Add(new BreadcrumbItem("Loan Detail", $"/my-loans/{LoanId}"));
        breadcrumbs.Add(new BreadcrumbItem("Auto-Debit", null, disabled: true));
    }

    private async Task LoadMandateStatusAsync()
    {
        isLoading = true;
        errorMessage = null;

        try
        {
            var response = await PaymentsApiClient.GetAutoDebitStatusAsync(LoanId);

            if (response.Success)
            {
                mandate = response.Data;
            }
            else
            {
                errorMessage = response.Message ?? "Failed to load mandate status.";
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

    private async Task SetupMandateAsync()
    {
        isProcessing = true;

        try
        {
            var response = await PaymentsApiClient.SetupAutoDebitAsync(LoanId);

            if (response.Success && response.Data is not null)
            {
                Navigation.NavigateTo(response.Data.AuthorizationUrl, forceLoad: true);
            }
            else
            {
                errorMessage = response.Message ?? "Failed to initiate mandate setup.";
            }
        }
        catch (Exception ex)
        {
            errorMessage = $"An error occurred: {ex.Message}";
        }
        finally
        {
            isProcessing = false;
        }
    }

    private async Task ConfirmCancelMandateAsync()
    {
        var result = await DialogService.ShowMessageBox(
            "Cancel Auto-Debit",
            "Are you sure you want to cancel your auto-debit mandate? " +
            "You will need to make future EMI payments manually.",
            yesText: "Yes, Cancel",
            cancelText: "Keep Active");

        if (result == true)
        {
            await CancelMandateAsync();
        }
    }

    private async Task CancelMandateAsync()
    {
        if (mandate is null)
        {
            return;
        }

        isProcessing = true;

        try
        {
            var response = await PaymentsApiClient.CancelAutoDebitAsync(mandate.Id);

            if (response.Success)
            {
                await LoadMandateStatusAsync();
            }
            else
            {
                errorMessage = response.Message ?? "Failed to cancel mandate.";
            }
        }
        catch (Exception ex)
        {
            errorMessage = $"An error occurred: {ex.Message}";
        }
        finally
        {
            isProcessing = false;
        }
    }
}
