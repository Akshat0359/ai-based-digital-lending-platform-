using Microsoft.AspNetCore.Components;
using MudBlazor;
using VelocityCredit.AdminApiClient.Exceptions;
using VelocityCredit.AdminApiClient.Services;
using VelocityCredit.AdminUi.Components;
using VelocityCredit.Contracts.Admin;
using VelocityCredit.Contracts.Payments;

namespace VelocityCredit.AdminUi.Pages;

/// <summary>
/// Admin disbursements workspace — lookup by loan ID, initiate a new
/// disbursement for a sanctioned loan, or retry a failed transfer.
/// Routes: /admin/disbursements, /admin/disbursements/loan/{LoanIdRoute}
/// </summary>
public partial class AdminDisbursements : ComponentBase
{
    private string? loanIdInput;
    private Guid? currentLoanId;
    private DisbursementTransferDto? disbursement;
    private bool isLookupBusy;
    private bool isMutating;
    private string? errorMessage;

    /// <summary>Optional loan ID supplied via the deep-link route.</summary>
    [Parameter]
    public Guid? LoanIdRoute { get; set; }

    private Guid? loadedLoanId;

    /// <summary>Gets or sets the admin disbursements API client.</summary>
    [Inject]
    public IAdminDisbursementsApiClient AdminDisbursementsApiClient { get; set; } = default!;

    /// <summary>Gets or sets the dialog service.</summary>
    [Inject]
    public IDialogService DialogService { get; set; } = default!;

    /// <summary>Gets or sets the snackbar service for transient notifications.</summary>
    [Inject]
    public ISnackbar Snackbar { get; set; } = default!;

    private bool hasLoanId => currentLoanId.HasValue;

    /// <inheritdoc/>
    /// <remarks>
    /// Loading is driven from <see cref="OnParametersSetAsync"/> so the page
    /// reacts to route-parameter changes when Blazor reuses the component
    /// instance between <c>/admin/disbursements/loan/{A}</c> and <c>{B}</c>,
    /// and — critically — clears state when navigating back to the base
    /// <c>/admin/disbursements</c> route so the admin is not shown stale data
    /// for the previously deep-linked loan.
    /// </remarks>
    protected override async Task OnParametersSetAsync()
    {
        if (LoanIdRoute is null || LoanIdRoute == Guid.Empty)
        {
            // Navigated from deep-link → base route; clear any prior loan context.
            if (loadedLoanId is not null)
            {
                loadedLoanId = null;
                currentLoanId = null;
                loanIdInput = null;
                disbursement = null;
                errorMessage = null;
            }
            return;
        }

        if (LoanIdRoute == loadedLoanId)
            return;

        loadedLoanId = LoanIdRoute;
        currentLoanId = LoanIdRoute;
        loanIdInput = LoanIdRoute.Value.ToString();
        await LoadAsync();
    }

    private void HandleLoanIdChanged(string? value)
    {
        loanIdInput = value;
    }

    private async Task LookupAsync()
    {
        if (!Guid.TryParse(loanIdInput, out var parsed) || parsed == Guid.Empty)
        {
            errorMessage = "Enter a valid loan ID (GUID) to look up a disbursement.";
            return;
        }

        currentLoanId = parsed;
        loadedLoanId = parsed;
        await LoadAsync();
    }

    private async Task LoadAsync()
    {
        if (currentLoanId is null)
            return;

        isLookupBusy = true;
        errorMessage = null;
        disbursement = null;
        var targetLoanId = currentLoanId.Value;

        try
        {
            var response = await AdminDisbursementsApiClient.GetDisbursementByLoanAsync(targetLoanId);

            // Ignore stale responses if the admin has moved on.
            if (currentLoanId != targetLoanId) return;

            if (response is { Success: true, Data: not null })
            {
                disbursement = response.Data;
            }
            else
            {
                errorMessage = response.Message ?? "Failed to load disbursement.";
            }
        }
        catch (ResourceNotFoundException)
        {
            // No disbursement on file for this loan is a valid state — the
            // page renders the "initiate" CTA rather than surfacing an error.
            if (currentLoanId == targetLoanId)
            {
                disbursement = null;
                errorMessage = null;
            }
        }
        catch (Exception ex)
        {
            if (currentLoanId == targetLoanId)
            {
                errorMessage = $"Error loading disbursement: {ex.Message}";
            }
        }
        finally
        {
            if (currentLoanId == targetLoanId)
            {
                isLookupBusy = false;
            }
        }
    }

    private async Task InitiateAsync()
    {
        if (currentLoanId is null) return;

        var parameters = new DialogParameters
        {
            { nameof(InitiateDisbursementDialog.LoanId), currentLoanId.Value }
        };

        var options = new DialogOptions
        {
            CloseOnEscapeKey = true,
            MaxWidth = MaxWidth.Small,
            FullWidth = true
        };

        var dialog = await DialogService.ShowAsync<InitiateDisbursementDialog>(
            "Initiate Disbursement", parameters, options);
        var result = await dialog.Result;

        if (result is null || result.Canceled || result.Data is not AdminDisbursementRequest request)
            return;

        isMutating = true;
        errorMessage = null;

        try
        {
            var response = await AdminDisbursementsApiClient.InitiateDisbursementAsync(
                currentLoanId.Value, request);

            if (response is { Success: true, Data: not null })
            {
                disbursement = response.Data;
                Snackbar.Add("Disbursement initiated.", Severity.Success);
            }
            else
            {
                errorMessage = response.Message ?? "Failed to initiate disbursement.";
                Snackbar.Add(errorMessage, Severity.Error);
            }
        }
        catch (ValidationException ex)
        {
            errorMessage = ex.Message;
            Snackbar.Add(ex.Message, Severity.Warning);
        }
        catch (Exception ex)
        {
            errorMessage = $"Error initiating disbursement: {ex.Message}";
            Snackbar.Add(errorMessage, Severity.Error);
        }
        finally
        {
            isMutating = false;
        }
    }

    private async Task RetryAsync()
    {
        if (disbursement is null) return;

        isMutating = true;
        errorMessage = null;

        try
        {
            var response = await AdminDisbursementsApiClient.RetryDisbursementAsync(disbursement.Id);
            if (response is { Success: true, Data: not null })
            {
                disbursement = response.Data;
                Snackbar.Add("Disbursement retry initiated.", Severity.Success);
            }
            else
            {
                Snackbar.Add(
                    response.Message ?? "Retry is not yet implemented on the backend.",
                    Severity.Warning);
            }
        }
        catch (ValidationException ex)
        {
            // Backend currently returns 400 with a stub message; surface it as a warning.
            Snackbar.Add(ex.Message, Severity.Warning);
        }
        catch (Exception ex)
        {
            Snackbar.Add($"Retry failed: {ex.Message}", Severity.Error);
        }
        finally
        {
            isMutating = false;
        }
    }

    private string StatusBorderStyle()
    {
        if (disbursement is null) return string.Empty;
        var cssColor = disbursement.Status switch
        {
            Domain.Enums.DisbursementStatus.Completed => "var(--mud-palette-success)",
            Domain.Enums.DisbursementStatus.Failed => "var(--mud-palette-error)",
            Domain.Enums.DisbursementStatus.Processing => "var(--mud-palette-warning)",
            Domain.Enums.DisbursementStatus.Reversed => "var(--mud-palette-dark)",
            _ => "var(--mud-palette-info)"
        };
        return $"border-left: 4px solid {cssColor}; height: 100%;";
    }
}
