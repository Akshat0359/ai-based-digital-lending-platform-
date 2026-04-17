using Microsoft.AspNetCore.Components;
using MudBlazor;
using VelocityCredit.AdminApiClient.Services;
using VelocityCredit.Contracts.Lending;
using VelocityCredit.Domain.Enums;

namespace VelocityCredit.AdminUi.Pages;

/// <summary>
/// Admin KYC review page — shows full borrower profile and lets an admin
/// verify or reject a submitted KYC.
/// Route: /admin/kyc/{BorrowerId}
/// </summary>
public partial class AdminKycReview : ComponentBase
{
    private BorrowerProfileDto? borrower;
    private bool isLoading = true;
    private bool isSubmitting;
    private string? errorMessage;

    /// <summary>The borrower ID from the route.</summary>
    [Parameter]
    public Guid BorrowerId { get; set; }

    /// <summary>Gets or sets the admin borrowers API client.</summary>
    [Inject]
    public IAdminBorrowersApiClient AdminBorrowersApiClient { get; set; } = default!;

    /// <summary>Gets or sets the navigation manager.</summary>
    [Inject]
    public NavigationManager NavigationManager { get; set; } = default!;

    /// <summary>Gets or sets the dialog service.</summary>
    [Inject]
    public IDialogService DialogService { get; set; } = default!;

    /// <summary>Gets or sets the snackbar service.</summary>
    [Inject]
    public ISnackbar Snackbar { get; set; } = default!;

    private bool IsTerminalState =>
        borrower?.KycStatus == KycStatus.Verified
        || borrower?.KycStatus == KycStatus.Rejected;

    /// <inheritdoc/>
    protected override async Task OnInitializedAsync() => await LoadAsync();

    /// <inheritdoc/>
    protected override async Task OnParametersSetAsync()
    {
        if (borrower is not null && borrower.Id != BorrowerId)
        {
            await LoadAsync();
        }
    }

    private async Task LoadAsync()
    {
        isLoading = true;
        errorMessage = null;

        try
        {
            var response = await AdminBorrowersApiClient.GetBorrowerAsync(BorrowerId);
            if (response is { Success: true, Data: not null })
            {
                borrower = response.Data;
            }
            else
            {
                errorMessage = response.Message ?? "Borrower not found.";
            }
        }
        catch (Exception ex)
        {
            errorMessage = $"Failed to load borrower: {ex.Message}";
        }
        finally
        {
            isLoading = false;
        }
    }

    private void NavigateBack() => NavigationManager.NavigateTo("/admin/kyc");

    private async Task HandleVerify()
    {
        if (borrower is null || isSubmitting)
            return;

        var confirm = await DialogService.ShowMessageBox(
            "Verify KYC",
            $"Are you sure you want to mark {borrower.FirstName} {borrower.LastName}'s KYC as verified?",
            yesText: "Verify",
            cancelText: "Cancel");

        if (confirm != true)
            return;

        isSubmitting = true;
        StateHasChanged();
        try
        {
            var response = await AdminBorrowersApiClient.VerifyKycAsync(BorrowerId);
            if (response is { Success: true, Data: not null })
            {
                borrower = response.Data;
                Snackbar.Add("KYC verified successfully.", Severity.Success);
            }
            else
            {
                Snackbar.Add(response.Message ?? "Failed to verify KYC.", Severity.Error);
            }
        }
        catch (Exception ex)
        {
            Snackbar.Add($"Error verifying KYC: {ex.Message}", Severity.Error);
        }
        finally
        {
            isSubmitting = false;
            StateHasChanged();
        }
    }

    private async Task HandleReject()
    {
        if (borrower is null || isSubmitting)
            return;

        var parameters = new DialogParameters<RejectKycDialog>
        {
            { x => x.BorrowerName, $"{borrower.FirstName} {borrower.LastName}" }
        };

        var dialog = await DialogService.ShowAsync<RejectKycDialog>(
            "Reject KYC",
            parameters,
            new DialogOptions
            {
                MaxWidth = MaxWidth.Small,
                FullWidth = true,
                CloseButton = true
            });

        var result = await dialog.Result;
        if (result is null || result.Canceled)
            return;

        var reason = result.Data as string;
        if (string.IsNullOrWhiteSpace(reason))
            return;

        isSubmitting = true;
        StateHasChanged();
        try
        {
            var response = await AdminBorrowersApiClient.RejectKycAsync(
                BorrowerId, new RejectKycRequest { RejectionReason = reason });

            if (response is { Success: true, Data: not null })
            {
                borrower = response.Data;
                Snackbar.Add("KYC rejected.", Severity.Warning);
            }
            else
            {
                Snackbar.Add(response.Message ?? "Failed to reject KYC.", Severity.Error);
            }
        }
        catch (Exception ex)
        {
            Snackbar.Add($"Error rejecting KYC: {ex.Message}", Severity.Error);
        }
        finally
        {
            isSubmitting = false;
            StateHasChanged();
        }
    }

    internal static string FormatCurrency(decimal amount) => $"₹{amount:N2}";
}
