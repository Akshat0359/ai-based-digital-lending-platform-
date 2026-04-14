using Microsoft.AspNetCore.Components;
using MudBlazor;
using VelocityCredit.ApiClient.Services;
using VelocityCredit.Contracts.AI;
using VelocityCredit.Contracts.Lending;

namespace VelocityCredit.Ui.Pages;

/// <summary>
/// AI Credit Assessment page (Screen 33).
/// Displays the borrower's VelocityCredit score, risk factors,
/// improvement suggestions, and allows requesting a new score.
/// </summary>
public partial class CreditAssessment : ComponentBase
{
    private CreditAssessmentDto? existingAssessment;
    private CreditScoreResponseDto? newScore;
    private List<LoanProductDto> products = [];
    private bool isLoadingAssessment = true;
    private bool isLoadingProducts = true;
    private bool isScoring;
    private string? errorMessage;
    private string? scoringError;

    private Guid selectedProductId;
    private decimal loanAmount = 500_000;
    private int tenureMonths = 24;

    /// <summary>Gets or sets the AI API client.</summary>
    [Inject]
    public IAiApiClient AiApiClient { get; set; } = default!;

    /// <summary>Gets or sets the borrower API client.</summary>
    [Inject]
    public IBorrowerApiClient BorrowerApiClient { get; set; } = default!;

    /// <summary>Gets or sets the loan products API client.</summary>
    [Inject]
    public ILoanProductsApiClient LoanProductsApiClient { get; set; } = default!;

    /// <summary>Gets or sets the navigation manager.</summary>
    [Inject]
    public NavigationManager NavigationManager { get; set; } = default!;

    private Guid borrowerId;

    /// <inheritdoc/>
    protected override async Task OnInitializedAsync()
    {
        await Task.WhenAll(LoadProfileAndAssessmentAsync(), LoadProductsAsync());
    }

    private async Task LoadProfileAndAssessmentAsync()
    {
        isLoadingAssessment = true;
        try
        {
            var profileResponse = await BorrowerApiClient.GetProfileAsync();
            if (!profileResponse.Success || profileResponse.Data is null)
            {
                errorMessage = "Please complete your borrower profile first.";
                return;
            }

            borrowerId = profileResponse.Data.Id;

            var response = await AiApiClient.GetCreditAssessmentByBorrowerAsync(borrowerId);
            if (response.Success && response.Data is not null)
            {
                existingAssessment = response.Data;
            }
        }
        catch (Exception ex)
        {
            errorMessage = $"An error occurred: {ex.Message}";
        }
        finally
        {
            isLoadingAssessment = false;
        }
    }

    private async Task LoadProductsAsync()
    {
        isLoadingProducts = true;
        try
        {
            var response = await LoanProductsApiClient.GetProductsAsync(1, 50);
            if (response.Success && response.Data is not null)
            {
                products = [.. response.Data.Items];
                if (products.Count > 0)
                    selectedProductId = products[0].Id;
            }
        }
        catch
        {
            // Non-critical — user can still view existing assessment
        }
        finally
        {
            isLoadingProducts = false;
        }
    }

    private async Task RequestCreditScoreAsync()
    {
        if (borrowerId == Guid.Empty) return;

        isScoring = true;
        scoringError = null;
        newScore = null;

        try
        {
            var request = new GetCreditScoreRequest
            {
                BorrowerId = borrowerId,
                LoanProductId = selectedProductId,
                LoanAmount = loanAmount,
                TenureMonths = tenureMonths,
                ProposedEmi = 0 // Server calculates
            };

            var response = await AiApiClient.GetCreditScoreAsync(request);

            if (response.Success && response.Data is not null)
            {
                newScore = response.Data;
            }
            else
            {
                scoringError = response.Message ?? "Failed to get credit score. Please try again.";
            }
        }
        catch (Exception ex)
        {
            scoringError = $"An error occurred: {ex.Message}";
        }
        finally
        {
            isScoring = false;
        }
    }

    /// <summary>Returns the display score — new score takes precedence over existing.</summary>
    internal int DisplayScore => newScore?.VelocityScore ?? existingAssessment?.VelocityScore ?? 0;

    /// <summary>Returns the display risk level.</summary>
    internal string DisplayRiskLevel => newScore?.RiskLevel ?? existingAssessment?.RiskLevel ?? "Unknown";

    /// <summary>Returns the display risk factors.</summary>
    internal List<string> DisplayRiskFactors =>
        newScore?.RiskFactors ?? existingAssessment?.RiskFactors ?? [];

    /// <summary>Returns the display improvement suggestions.</summary>
    internal List<string> DisplaySuggestions =>
        newScore?.ImprovementSuggestions ?? existingAssessment?.ImprovementSuggestions ?? [];

    /// <summary>Whether we have any score data to display.</summary>
    internal bool HasScoreData => newScore is not null || existingAssessment is not null;

    internal static Color GetRiskColor(string riskLevel) => riskLevel switch
    {
        "Low" => Color.Success,
        "Medium" => Color.Warning,
        "High" => Color.Error,
        "VeryHigh" => Color.Error,
        _ => Color.Default
    };

    internal static string GetRiskIcon(string riskLevel) => riskLevel switch
    {
        "Low" => Icons.Material.Filled.CheckCircle,
        "Medium" => Icons.Material.Filled.Warning,
        "High" => Icons.Material.Filled.Error,
        "VeryHigh" => Icons.Material.Filled.Dangerous,
        _ => Icons.Material.Filled.Help
    };
}
