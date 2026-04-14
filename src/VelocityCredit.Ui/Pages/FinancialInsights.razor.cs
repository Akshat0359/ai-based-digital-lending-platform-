using Microsoft.AspNetCore.Components;
using MudBlazor;
using VelocityCredit.ApiClient.Services;
using VelocityCredit.Contracts.AI;

namespace VelocityCredit.Ui.Pages;

/// <summary>
/// Financial Insights page (Screen 37).
/// Displays financial health score, risk factor analysis,
/// recommendations, and anomaly alerts with dismiss capability.
/// </summary>
public partial class FinancialInsights : ComponentBase
{
    private FinancialHealthResponseDto? health;
    private List<AnomalyAlertDto> alerts = [];
    private bool isLoadingHealth = true;
    private bool isLoadingAlerts = true;
    private bool isDismissing;
    private string? errorMessage;
    private Guid borrowerId;

    // Dismiss dialog state
    private bool showDismissDialog;
    private Guid dismissAlertId;
    private string dismissReason = string.Empty;

    /// <summary>Gets or sets the AI API client.</summary>
    [Inject]
    public IAiApiClient AiApiClient { get; set; } = default!;

    /// <summary>Gets or sets the borrower API client.</summary>
    [Inject]
    public IBorrowerApiClient BorrowerApiClient { get; set; } = default!;

    /// <summary>Gets or sets the snackbar service.</summary>
    [Inject]
    public ISnackbar Snackbar { get; set; } = default!;

    /// <inheritdoc/>
    protected override async Task OnInitializedAsync()
    {
        try
        {
            var profileResponse = await BorrowerApiClient.GetProfileAsync();
            if (!profileResponse.Success || profileResponse.Data is null)
            {
                errorMessage = "Please complete your borrower profile first.";
                isLoadingHealth = false;
                isLoadingAlerts = false;
                return;
            }

            borrowerId = profileResponse.Data.Id;
            await Task.WhenAll(LoadHealthAsync(), LoadAlertsAsync());
        }
        catch (Exception ex)
        {
            errorMessage = $"An error occurred: {ex.Message}";
            isLoadingHealth = false;
            isLoadingAlerts = false;
        }
    }

    private async Task LoadHealthAsync()
    {
        isLoadingHealth = true;
        try
        {
            var response = await AiApiClient.GetFinancialHealthAsync(borrowerId);
            if (response.Success && response.Data is not null)
            {
                health = response.Data;
            }
            else
            {
                errorMessage = response.Message ?? "Failed to load financial health.";
            }
        }
        catch (Exception ex)
        {
            errorMessage = $"An error occurred: {ex.Message}";
        }
        finally
        {
            isLoadingHealth = false;
        }
    }

    private async Task LoadAlertsAsync()
    {
        isLoadingAlerts = true;
        try
        {
            var response = await AiApiClient.GetAnomalyAlertsAsync(borrowerId);
            if (response.Success && response.Data is not null)
            {
                alerts = response.Data
                    .OrderByDescending(a => GetSeverityOrder(a.Severity))
                    .ToList();
            }
        }
        catch
        {
            // Non-critical — anomaly alerts may fail independently
        }
        finally
        {
            isLoadingAlerts = false;
        }
    }

    private void OpenDismissDialog(Guid alertId)
    {
        dismissAlertId = alertId;
        dismissReason = string.Empty;
        showDismissDialog = true;
    }

    private void CloseDismissDialog()
    {
        showDismissDialog = false;
    }

    private async Task ConfirmDismissAsync()
    {
        if (string.IsNullOrWhiteSpace(dismissReason) || dismissReason.Length < 10) return;

        isDismissing = true;
        try
        {
            var request = new DismissAnomalyAlertRequest
            {
                DismissalReason = dismissReason.Trim()
            };
            var response = await AiApiClient.DismissAnomalyAlertAsync(dismissAlertId, request);
            if (response.Success)
            {
                alerts = alerts.Where(a => a.Id != dismissAlertId).ToList();
                Snackbar.Add("Alert dismissed successfully.", Severity.Success);
                showDismissDialog = false;
            }
            else
            {
                Snackbar.Add(response.Message ?? "Failed to dismiss alert.", Severity.Error);
            }
        }
        catch (Exception ex)
        {
            Snackbar.Add($"Error: {ex.Message}", Severity.Error);
        }
        finally
        {
            isDismissing = false;
        }
    }

    internal static Color GetHealthColor(int score) => score switch
    {
        >= 70 => Color.Success,
        >= 40 => Color.Warning,
        _ => Color.Error
    };

    internal static string GetHealthCategory(int score) => score switch
    {
        >= 70 => "Healthy",
        >= 40 => "At Risk",
        _ => "Critical"
    };

    internal static Color GetSeverityColor(string severity) => severity switch
    {
        "High" => Color.Error,
        "Medium" => Color.Warning,
        "Low" => Color.Info,
        _ => Color.Default
    };

    internal static string GetSeverityIcon(string severity) => severity switch
    {
        "High" => Icons.Material.Filled.Error,
        "Medium" => Icons.Material.Filled.Warning,
        "Low" => Icons.Material.Filled.Info,
        _ => Icons.Material.Filled.Help
    };

    private static int GetSeverityOrder(string severity) => severity switch
    {
        "High" => 3,
        "Medium" => 2,
        "Low" => 1,
        _ => 0
    };
}
