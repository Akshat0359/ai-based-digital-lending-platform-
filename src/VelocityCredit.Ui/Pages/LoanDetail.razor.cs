using Microsoft.AspNetCore.Components;
using MudBlazor;
using VelocityCredit.ApiClient.Services;
using VelocityCredit.Contracts.Lending;
using VelocityCredit.Domain.Enums;

namespace VelocityCredit.Ui.Pages;

/// <summary>
/// Loan detail page displaying key metrics, upcoming EMIs, and status history.
/// Route: /my-loans/{LoanId}
/// </summary>
public partial class LoanDetail : ComponentBase
{
    private LoanDetailDto? loan;
    private bool isLoading = true;
    private string? errorMessage;

    private List<BreadcrumbItem> breadcrumbs = [];

    /// <summary>Gets or sets the loan ID from the route parameter.</summary>
    [Parameter]
    public Guid LoanId { get; set; }

    /// <summary>Gets or sets the loans API client.</summary>
    [Inject]
    public ILoansApiClient LoansApiClient { get; set; } = default!;

    /// <inheritdoc/>
    protected override async Task OnInitializedAsync()
    {
        breadcrumbs =
        [
            new BreadcrumbItem("My Loans", href: "/my-loans"),
            new BreadcrumbItem("Loan Detail", href: null, disabled: true)
        ];

        await LoadLoanAsync();
    }

    /// <inheritdoc/>
    protected override async Task OnParametersSetAsync()
    {
        // Re-load if navigating between loan details
        if (loan is not null && loan.Id != LoanId)
        {
            await LoadLoanAsync();
        }
    }

    private async Task LoadLoanAsync()
    {
        isLoading = true;
        errorMessage = null;

        try
        {
            var response = await LoansApiClient.GetLoanAsync(LoanId);

            if (response.Success && response.Data is not null)
            {
                loan = response.Data;

                breadcrumbs =
                [
                    new BreadcrumbItem("My Loans", href: "/my-loans"),
                    new BreadcrumbItem(loan.LoanNumber, href: null, disabled: true)
                ];
            }
            else
            {
                errorMessage = response.Message ?? "Failed to load loan details. Please try again.";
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

    private static Color GetLoanStatusColor(LoanStatus status) => status switch
    {
        LoanStatus.Active => Color.Success,
        LoanStatus.PendingDisbursement => Color.Info,
        LoanStatus.Closed => Color.Default,
        LoanStatus.DefaultedNPA => Color.Error,
        LoanStatus.WrittenOff => Color.Error,
        _ => Color.Default
    };

    private static double GetProgressPct(LoanDetailDto loan) =>
        loan.TenureMonths > 0
            ? (double)loan.PaidEmiCount / loan.TenureMonths * 100
            : 0;

    private static Color GetEmiStatusColor(EmiStatus status) => status switch
    {
        EmiStatus.Upcoming => Color.Info,
        EmiStatus.Due => Color.Warning,
        EmiStatus.Overdue => Color.Error,
        EmiStatus.Paid => Color.Success,
        EmiStatus.PartiallyPaid => Color.Warning,
        EmiStatus.Waived => Color.Default,
        _ => Color.Default
    };
}
