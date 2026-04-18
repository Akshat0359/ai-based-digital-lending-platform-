using Microsoft.AspNetCore.Components;
using MudBlazor;
using VelocityCredit.ApiClient.Exceptions;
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
    private AiStatusDto? aiStatus;

    /// <summary>True when ONNX models are missing — we show a banner, and disable + relabel the **Get AI Credit Score** button.</summary>
    private bool IsCreditScoringOffline =>
        aiStatus is not null && !aiStatus.OnnxModelsReady;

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
        await Task.WhenAll(
            LoadProfileAndAssessmentAsync(),
            LoadProductsAsync(),
            LoadAiStatusAsync());
    }

    private async Task LoadAiStatusAsync()
    {
        try
        {
            var response = await AiApiClient.GetStatusAsync();
            if (response.Success && response.Data is not null)
            {
                aiStatus = response.Data;
            }
        }
        catch
        {
            // Best-effort only — we'd rather render the page without the banner
            // than block on a transient status-check failure.
            aiStatus = null;
        }
    }

    private async Task LoadProfileAndAssessmentAsync()
    {
        isLoadingAssessment = true;
        try
        {
            // Step 1: fetch the borrower profile. A 404 (or a failed response)
            // here means the user has not completed onboarding yet.
            BorrowerProfileDto? profile;
            try
            {
                var profileResponse = await BorrowerApiClient.GetProfileAsync();
                if (!profileResponse.Success || profileResponse.Data is null)
                {
                    errorMessage = "Please complete your borrower profile first.";
                    return;
                }
                profile = profileResponse.Data;
            }
            catch (ResourceNotFoundException)
            {
                errorMessage = "Please complete your borrower profile first.";
                return;
            }

            borrowerId = profile.Id;

            // Step 2: fetch the existing credit assessment, if any. A 404 here
            // is a normal state — the borrower simply hasn't run an assessment
            // yet — and MUST NOT be reported as "complete your profile first".
            try
            {
                var response = await AiApiClient.GetCreditAssessmentByBorrowerAsync(borrowerId);
                if (response.Success && response.Data is not null)
                {
                    existingAssessment = response.Data;
                }
            }
            catch (ResourceNotFoundException)
            {
                existingAssessment = null; // no assessment yet — not an error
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
            var proposedEmi = CalculateEmi(loanAmount, GetSelectedInterestRate(), tenureMonths);

            var request = new GetCreditScoreRequest
            {
                BorrowerId = borrowerId,
                LoanProductId = selectedProductId,
                LoanAmount = loanAmount,
                TenureMonths = tenureMonths,
                ProposedEmi = proposedEmi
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

    private decimal GetSelectedInterestRate()
    {
        var product = products.FirstOrDefault(p => p.Id == selectedProductId);
        return product?.InterestRatePerAnnum ?? 12m;
    }

    /// <summary>
    /// Calculates EMI using the standard reducing-balance formula:
    /// EMI = P × r × (1+r)^n / ((1+r)^n - 1)
    /// </summary>
    public static decimal CalculateEmi(decimal principal, decimal annualRate, int tenureMonths)
    {
        if (principal <= 0 || tenureMonths <= 0)
            return 0;

        if (annualRate <= 0)
            return Math.Round(principal / tenureMonths, 2, MidpointRounding.AwayFromZero);

        var monthlyRate = annualRate / 12m / 100m;
        var factor = (decimal)Math.Pow((double)(1m + monthlyRate), tenureMonths);
        var emi = principal * monthlyRate * factor / (factor - 1m);
        return Math.Round(emi, 2, MidpointRounding.AwayFromZero);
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
