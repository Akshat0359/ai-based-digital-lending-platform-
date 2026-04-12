using Microsoft.AspNetCore.Components;
using VelocityCredit.ApiClient.Services;
using VelocityCredit.Contracts.Lending;

namespace VelocityCredit.Ui.Pages;

/// <summary>
/// EMI calculator page — publicly accessible, no auth required.
/// Uses the loan products API calculator endpoint for server-side computation.
/// </summary>
public partial class EmiCalculator : ComponentBase
{
    private decimal loanAmount = 500000m;
    private decimal interestRate = 12m;
    private int tenureMonths = 24;
    private EmiCalculationDto? result;
    private bool isCalculating;
    private string? errorMessage;

    /// <summary>Gets or sets the loan products API client (anonymous access).</summary>
    [Inject]
    public ILoanProductsApiClient LoanProductsApiClient { get; set; } = default!;

    /// <inheritdoc/>
    protected override async Task OnInitializedAsync()
    {
        // Pre-calculate with default values so the result panel isn't empty on load
        await CalculateAsync();
    }

    private async Task CalculateAsync()
    {
        isCalculating = true;
        errorMessage = null;

        try
        {
            var response = await LoanProductsApiClient.CalculateEmiAsync(
                loanAmount,
                interestRate,
                tenureMonths);

            if (response.Success && response.Data is not null)
            {
                result = response.Data;
            }
            else
            {
                errorMessage = response.Message ?? "Calculation failed. Please try again.";
                result = null;
            }
        }
        catch (Exception ex)
        {
            errorMessage = $"An error occurred: {ex.Message}";
            result = null;
        }
        finally
        {
            isCalculating = false;
        }
    }

    private async Task OnParameterChangedAsync() => await CalculateAsync();
}
