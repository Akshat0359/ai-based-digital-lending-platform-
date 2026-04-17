using Microsoft.AspNetCore.Components;
using MudBlazor;
using VelocityCredit.ApiClient.Exceptions;
using VelocityCredit.AdminApiClient.Services;
using VelocityCredit.Contracts.Admin;
using VelocityCredit.Domain.Enums;

namespace VelocityCredit.AdminUi.Pages;

/// <summary>
/// Admin Dashboard page displaying platform-wide KPIs, charts, and quick actions.
/// Auto-refreshes every 5 minutes when active.
/// </summary>
public partial class AdminDashboard : ComponentBase, IDisposable
{
    private DashboardStatsDto? stats;
    private readonly ChartDataDto?[] chartData = new ChartDataDto?[4];
    private bool isLoading = true;
    private bool isRefreshing;
    private string? errorMessage;
    private System.Threading.Timer? autoRefreshTimer;
    private bool hasRendered;

    private static readonly string[] PortfolioLabels = ["Active", "Overdue", "NPA", "Closed"];

    /// <summary>Gets or sets the admin dashboard API client.</summary>
    [Inject]
    public IAdminDashboardApiClient DashboardApiClient { get; set; } = default!;

    /// <summary>Gets or sets the navigation manager.</summary>
    [Inject]
    public NavigationManager NavigationManager { get; set; } = default!;

    /// <summary>Gets or sets the snackbar service.</summary>
    [Inject]
    public ISnackbar Snackbar { get; set; } = default!;

    /// <inheritdoc/>
    protected override async Task OnInitializedAsync()
    {
        await LoadDataAsync();
    }

    /// <inheritdoc/>
    protected override void OnAfterRender(bool firstRender)
    {
        if (firstRender && !hasRendered)
        {
            hasRendered = true;
            autoRefreshTimer = new System.Threading.Timer(
                async _ => await InvokeAsync(async () =>
                {
                    await LoadDataAsync();
                    StateHasChanged();
                }),
                state: null,
                dueTime: TimeSpan.FromMinutes(5),
                period: TimeSpan.FromMinutes(5));
        }
    }

    private async Task LoadDataAsync()
    {
        isLoading = stats is null;
        errorMessage = null;

        try
        {
            var statsTask = DashboardApiClient.GetStatsAsync();
            var funnelTask = DashboardApiClient.GetChartDataAsync(DashboardChartMetric.ApplicationFunnel);
            var disbursementTask = DashboardApiClient.GetChartDataAsync(DashboardChartMetric.MonthlyDisbursement);
            var portfolioTask = DashboardApiClient.GetChartDataAsync(DashboardChartMetric.PortfolioQuality);
            var collectionTask = DashboardApiClient.GetChartDataAsync(DashboardChartMetric.CollectionEfficiency);

            await Task.WhenAll(statsTask, funnelTask, disbursementTask, portfolioTask, collectionTask);

            var statsResponse = statsTask.Result;
            if (statsResponse.Success && statsResponse.Data is not null)
            {
                stats = statsResponse.Data;
            }
            else
            {
                errorMessage = statsResponse.Message ?? "Failed to load dashboard statistics.";
            }

            SetChartDataFromResponse(0, funnelTask.Result);
            SetChartDataFromResponse(1, disbursementTask.Result);
            SetChartDataFromResponse(2, portfolioTask.Result);
            SetChartDataFromResponse(3, collectionTask.Result);
        }
        catch (Exception ex)
        {
            errorMessage = $"An error occurred loading the dashboard: {ex.Message}";
        }
        finally
        {
            isLoading = false;
        }
    }

    private void SetChartDataFromResponse(int index, Contracts.Common.ApiResponse<ChartDataDto> response)
    {
        chartData[index] = response is { Success: true, Data: not null } ? response.Data : null;
    }

    private async Task HandleRefreshAsync()
    {
        isRefreshing = true;
        StateHasChanged();

        try
        {
            var response = await DashboardApiClient.RefreshAsync();

            if (response is { Success: true, Data: not null } && response.Data.Accepted)
            {
                Snackbar.Add("Dashboard refresh initiated. Data will update shortly.", Severity.Success);
                await LoadDataAsync();
            }
            else
            {
                Snackbar.Add(response.Message ?? "Refresh request could not be processed.", Severity.Warning);
            }
        }
        catch (RateLimitExceededException)
        {
            Snackbar.Add("Dashboard was refreshed recently. Please wait before trying again.", Severity.Info);
        }
        catch (Exception ex)
        {
            Snackbar.Add($"Refresh failed: {ex.Message}", Severity.Error);
        }
        finally
        {
            isRefreshing = false;
            StateHasChanged();
        }
    }

    private static List<ChartSeries> GetChartSeries(ChartDataDto chart)
    {
        return chart.Datasets.Select(ds => new ChartSeries
        {
            Name = ds.Label,
            Data = ds.Data.Select(d => (double)d).ToArray()
        }).ToList();
    }

    private double[] GetPortfolioData()
    {
        if (stats?.PortfolioBreakdown is null)
        {
            return [0, 0, 0, 0];
        }

        var pb = stats.PortfolioBreakdown;
        return
        [
            (double)pb.Active.Amount,
            (double)pb.Overdue.Amount,
            (double)pb.Npa.Amount,
            (double)pb.Closed.Amount
        ];
    }

    /// <summary>
    /// Formats a decimal amount using the Indian numbering system with ₹ prefix.
    /// Examples: ₹1.2K, ₹45.3L, ₹12.5Cr
    /// </summary>
    internal static string FormatIndianCurrency(decimal amount)
    {
        return amount switch
        {
            >= 1_00_00_000m => $"₹{amount / 1_00_00_000m:F1}Cr",
            >= 1_00_000m => $"₹{amount / 1_00_000m:F1}L",
            >= 1_000m => $"₹{amount / 1_000m:F1}K",
            _ => $"₹{amount:N0}"
        };
    }

    internal static string GetCollectionRateColor(decimal rate) => rate switch
    {
        >= 95m => "var(--mud-palette-success)",
        >= 85m => "var(--mud-palette-warning)",
        _ => "var(--mud-palette-error)"
    };

    internal static string GetDefaultRateColor(decimal rate) => rate switch
    {
        <= 2m => "var(--mud-palette-success)",
        <= 3m => "var(--mud-palette-warning)",
        _ => "var(--mud-palette-error)"
    };

    /// <inheritdoc/>
    public void Dispose()
    {
        autoRefreshTimer?.Dispose();
    }
}
