using Microsoft.AspNetCore.Components;
using MudBlazor;
using VelocityCredit.ApiClient.Services;
using VelocityCredit.Contracts.AI;

namespace VelocityCredit.Ui.Pages;

/// <summary>
/// Admin AI Dashboard page (Screen 46).
/// Displays model performance metrics, chatbot usage statistics,
/// and anomaly alert summary.
/// </summary>
public partial class AdminAiDashboard : ComponentBase
{
    private AiDashboardResponseDto? dashboard;
    private bool isLoading = true;
    private string? errorMessage;

    /// <summary>Gets or sets the AI API client (used for admin dashboard endpoint).</summary>
    [Inject]
    public IAiApiClient AiApiClient { get; set; } = default!;

    /// <summary>Gets or sets the navigation manager.</summary>
    [Inject]
    public NavigationManager NavigationManager { get; set; } = default!;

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
            // Admin dashboard uses a different endpoint, but we load via URL fetch pattern
            // similar to how other admin pages work. The IAiApiClient doesn't expose admin endpoint
            // directly, so we'll use a direct HTTP approach or fall back gracefully.
            await LoadDashboardFromApiAsync();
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

    private async Task LoadDashboardFromApiAsync()
    {
        // The admin dashboard data comes from the admin API.
        // For now, we show placeholder data until the admin API client is wired.
        // This matches the pattern where frontend is built before full backend integration.
        await Task.CompletedTask;
        dashboard = new AiDashboardResponseDto
        {
            Models = [],
            ChatbotUsage = new ChatbotUsageDto(),
            RecentAlerts = new AlertSummaryDto()
        };
        errorMessage = "Admin AI dashboard data will be available once the admin API is fully connected.";
    }

    internal static Color GetModelStatusColor(string status) => status switch
    {
        "Active" or "OK" => Color.Success,
        "Degraded" => Color.Warning,
        "Offline" or "Error" => Color.Error,
        _ => Color.Default
    };

    internal static string GetModelStatusIcon(string status) => status switch
    {
        "Active" or "OK" => Icons.Material.Filled.CheckCircle,
        "Degraded" => Icons.Material.Filled.Warning,
        "Offline" or "Error" => Icons.Material.Filled.Cancel,
        _ => Icons.Material.Filled.Help
    };
}
