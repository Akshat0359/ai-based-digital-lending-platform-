using Microsoft.AspNetCore.Components;
using MudBlazor;
using VelocityCredit.ApiClient.Services;
using VelocityCredit.Contracts.Lending;
using VelocityCredit.Domain.Enums;

namespace VelocityCredit.Ui.Pages;

/// <summary>
/// Full repayment schedule for a loan, showing all EMI installments with their status.
/// Route: /my-loans/{LoanId}/schedule
/// </summary>
public partial class RepaymentSchedule : ComponentBase
{
    private List<EmiDto> schedule = [];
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
            new BreadcrumbItem("Loan Detail", href: $"/my-loans/{LoanId}"),
            new BreadcrumbItem("Schedule", href: null, disabled: true)
        ];

        await LoadScheduleAsync();
    }

    private async Task LoadScheduleAsync()
    {
        isLoading = true;
        errorMessage = null;

        try
        {
            var response = await LoansApiClient.GetRepaymentScheduleAsync(LoanId);

            if (response.Success && response.Data is not null)
            {
                schedule = [.. response.Data.OrderBy(e => e.InstallmentNumber)];
            }
            else
            {
                errorMessage = response.Message ?? "Failed to load repayment schedule.";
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

    private static string RowStyle(EmiDto emi, int index) => emi.Status switch
    {
        EmiStatus.Overdue => "background-color: rgba(244, 67, 54, 0.05);",
        EmiStatus.Paid => "background-color: rgba(76, 175, 80, 0.05);",
        EmiStatus.Due => "background-color: rgba(255, 152, 0, 0.05);",
        _ => string.Empty
    };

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
