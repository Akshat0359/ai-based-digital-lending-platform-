using Microsoft.AspNetCore.Components;
using MudBlazor;
using VelocityCredit.ApiClient.Services;
using VelocityCredit.Contracts.Lending;
using VelocityCredit.Domain.Enums;

namespace VelocityCredit.Ui.Pages;

/// <summary>
/// Dashboard page displaying KYC status, active loan summary, next EMI, overdue info,
/// and recent applications for the authenticated borrower.
/// </summary>
public partial class Dashboard : ComponentBase
{
    private DashboardSummaryDto? dashboard;
    private bool isLoading = true;
    private string? errorMessage;

    /// <summary>Gets or sets the loans API client.</summary>
    [Inject]
    public ILoansApiClient LoansApiClient { get; set; } = default!;

    /// <inheritdoc/>
    protected override async Task OnInitializedAsync()
    {
        await LoadDashboardAsync();
    }

    private async Task LoadDashboardAsync()
    {
        isLoading = true;
        errorMessage = null;

        try
        {
            var response = await LoansApiClient.GetDashboardAsync();

            if (response.Success && response.Data is not null)
            {
                dashboard = response.Data;
            }
            else
            {
                errorMessage = response.Message ?? "Failed to load dashboard. Please try again.";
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

    private Severity KycAlertSeverity => dashboard?.KycStatus.Status switch
    {
        KycStatus.Pending => Severity.Info,
        KycStatus.Submitted => Severity.Info,
        KycStatus.Rejected => Severity.Error,
        _ => Severity.Normal
    };

    private string KycAlertIcon => dashboard?.KycStatus.Status switch
    {
        KycStatus.Pending => Icons.Material.Filled.Info,
        KycStatus.Submitted => Icons.Material.Filled.HourglassTop,
        KycStatus.Rejected => Icons.Material.Filled.Cancel,
        _ => Icons.Material.Filled.CheckCircle
    };

    private string KycAlertMessage => dashboard?.KycStatus.Status switch
    {
        KycStatus.Pending => "Your KYC verification is pending. Complete it to apply for loans.",
        KycStatus.Submitted => "Your KYC documents are under review. We'll notify you once verified.",
        KycStatus.Rejected => $"KYC rejected: {dashboard?.KycStatus.RejectionReason ?? "Please re-submit your documents."}",
        _ => string.Empty
    };

    private Color KycIconColor => dashboard?.KycStatus.Status switch
    {
        KycStatus.Verified => Color.Success,
        KycStatus.Submitted => Color.Info,
        KycStatus.Rejected => Color.Error,
        _ => Color.Warning
    };

    private static Color GetApplicationStatusColor(ApplicationStatus status) => status switch
    {
        ApplicationStatus.Draft => Color.Default,
        ApplicationStatus.Submitted => Color.Info,
        ApplicationStatus.UnderReview => Color.Warning,
        ApplicationStatus.Approved => Color.Success,
        ApplicationStatus.Rejected => Color.Error,
        ApplicationStatus.Cancelled => Color.Default,
        ApplicationStatus.Expired => Color.Warning,
        _ => Color.Default
    };
}
