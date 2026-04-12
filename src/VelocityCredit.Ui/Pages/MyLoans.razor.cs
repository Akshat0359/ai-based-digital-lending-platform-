using Microsoft.AspNetCore.Components;
using MudBlazor;
using VelocityCredit.ApiClient.Services;
using VelocityCredit.Contracts.Lending;
using VelocityCredit.Domain.Enums;

namespace VelocityCredit.Ui.Pages;

/// <summary>
/// Paginated list of the authenticated borrower's loans.
/// Each card navigates to the loan detail page.
/// </summary>
public partial class MyLoans : ComponentBase
{
    private List<LoanSummaryDto> loans = [];
    private bool isLoading = true;
    private string? errorMessage;
    private int currentPage = 1;
    private int totalPages = 1;
    private const int PageSize = 10;

    /// <summary>Gets or sets the loans API client.</summary>
    [Inject]
    public ILoansApiClient LoansApiClient { get; set; } = default!;

    /// <summary>Gets or sets the navigation manager.</summary>
    [Inject]
    public NavigationManager Navigation { get; set; } = default!;

    /// <inheritdoc/>
    protected override async Task OnInitializedAsync()
    {
        await LoadLoansAsync(1);
    }

    private async Task LoadLoansAsync(int page)
    {
        isLoading = true;
        errorMessage = null;

        try
        {
            var response = await LoansApiClient.GetMyLoansAsync(page, PageSize);

            if (response.Success && response.Data is not null)
            {
                loans = [.. response.Data.Items];
                currentPage = response.Data.PageNumber;
                totalPages = response.Data.TotalPages;
            }
            else
            {
                errorMessage = response.Message ?? "Failed to load loans. Please try again.";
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

    private async Task OnPageChangedAsync(int page)
    {
        currentPage = page;
        await LoadLoansAsync(page);
    }

    private void NavigateToLoan(Guid loanId)
    {
        Navigation.NavigateTo($"/my-loans/{loanId}");
    }

    private static Color GetLoanStatusColor(LoanStatus status) => status switch
    {
        LoanStatus.Active => Color.Success,
        LoanStatus.PendingDisbursement => Color.Info,
        LoanStatus.Closed => Color.Default,
        LoanStatus.DefaultedNPA => Color.Error,
        LoanStatus.WrittenOff => Color.Error,
        _ => Color.Default
    };
}
