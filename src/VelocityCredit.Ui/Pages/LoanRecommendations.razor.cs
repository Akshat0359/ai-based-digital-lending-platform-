using Microsoft.AspNetCore.Components;
using MudBlazor;
using VelocityCredit.ApiClient.Services;
using VelocityCredit.Contracts.AI;

namespace VelocityCredit.Ui.Pages;

/// <summary>
/// AI Loan Recommendations page (Screen 34).
/// Displays AI-recommended loan products sorted by match probability,
/// with eligibility status and "Apply Now" CTA for eligible products.
/// </summary>
public partial class LoanRecommendations : ComponentBase
{
    private LoanRecommendationResponseDto? recommendations;
    private bool isLoading = true;
    private string? errorMessage;

    /// <summary>Gets or sets the AI API client.</summary>
    [Inject]
    public IAiApiClient AiApiClient { get; set; } = default!;

    /// <summary>Gets or sets the borrower API client.</summary>
    [Inject]
    public IBorrowerApiClient BorrowerApiClient { get; set; } = default!;

    /// <summary>Gets or sets the navigation manager.</summary>
    [Inject]
    public NavigationManager NavigationManager { get; set; } = default!;

    private Guid borrowerId;

    /// <inheritdoc/>
    protected override async Task OnInitializedAsync()
    {
        await LoadRecommendationsAsync();
    }

    private async Task LoadRecommendationsAsync()
    {
        isLoading = true;
        errorMessage = null;

        try
        {
            var profileResponse = await BorrowerApiClient.GetProfileAsync();
            if (!profileResponse.Success || profileResponse.Data is null)
            {
                errorMessage = "Please complete your borrower profile first.";
                return;
            }

            borrowerId = profileResponse.Data.Id;

            var response = await AiApiClient.GetRecommendationsAsync(borrowerId);
            if (response.Success && response.Data is not null)
            {
                recommendations = response.Data;
            }
            else
            {
                errorMessage = response.Message ?? "Failed to load recommendations. Please try again.";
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

    private async Task RefreshRecommendationsAsync()
    {
        await LoadRecommendationsAsync();
    }

    private void ApplyForProduct(Guid productId)
    {
        NavigationManager.NavigateTo($"/loans/apply?productId={productId}");
    }

    private void ViewProductDetails(Guid productId)
    {
        NavigationManager.NavigateTo($"/loans/{productId}");
    }

    /// <summary>Returns time remaining until recommendations expire.</summary>
    internal string GetExpiryCountdown()
    {
        if (recommendations is null) return string.Empty;
        var remaining = recommendations.ExpiresAt - DateTimeOffset.UtcNow;
        if (remaining <= TimeSpan.Zero) return "Expired — refresh for new recommendations";
        return remaining.TotalHours >= 1
            ? $"Expires in {(int)remaining.TotalHours}h {remaining.Minutes}m"
            : $"Expires in {remaining.Minutes}m";
    }

    internal static Color GetMatchColor(decimal probability) => probability switch
    {
        >= 0.7m => Color.Success,
        >= 0.4m => Color.Warning,
        _ => Color.Error
    };

    internal static string GetMatchIcon(bool isEligible) =>
        isEligible ? Icons.Material.Filled.CheckCircle : Icons.Material.Filled.Cancel;

    internal static Color GetEligibilityColor(bool isEligible) =>
        isEligible ? Color.Success : Color.Error;
}
