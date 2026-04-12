using Microsoft.AspNetCore.Components;
using MudBlazor;
using VelocityCredit.ApiClient.Services;
using VelocityCredit.Contracts.Lending;
using VelocityCredit.Domain.Enums;

namespace VelocityCredit.Ui.Pages;

/// <summary>
/// Loan products catalogue page — publicly accessible, no auth required.
/// Displays all active loan products with key terms and an Apply Now CTA per card.
/// </summary>
public partial class LoanProducts : ComponentBase
{
    private List<LoanProductDto> products = [];
    private bool isLoading = true;
    private string? errorMessage;
    private int currentPage = 1;
    private int totalPages = 1;
    private const int PageSize = 20;

    /// <summary>Gets or sets the loan products API client (anonymous access).</summary>
    [Inject]
    public ILoanProductsApiClient LoanProductsApiClient { get; set; } = default!;

    /// <inheritdoc/>
    protected override async Task OnInitializedAsync()
    {
        await LoadProductsAsync(1);
    }

    private async Task LoadProductsAsync(int page)
    {
        isLoading = true;
        errorMessage = null;

        try
        {
            var response = await LoanProductsApiClient.GetProductsAsync(page, PageSize);

            if (response.Success && response.Data is not null)
            {
                products = [.. response.Data.Items];
                currentPage = response.Data.PageNumber;
                totalPages = response.Data.TotalPages;
            }
            else
            {
                errorMessage = response.Message ?? "Failed to load loan products.";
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

    private async Task OnPageChangedAsync(int page)
    {
        currentPage = page;
        await LoadProductsAsync(page);
    }

    private static Color GetProductColor(LoanProductType type) => type switch
    {
        LoanProductType.Personal => Color.Primary,
        LoanProductType.Business => Color.Secondary,
        LoanProductType.Education => Color.Info,
        LoanProductType.Emergency => Color.Warning,
        _ => Color.Default
    };

    private static string GetProductIcon(LoanProductType type) => type switch
    {
        LoanProductType.Personal => Icons.Material.Filled.Person,
        LoanProductType.Business => Icons.Material.Filled.Business,
        LoanProductType.Education => Icons.Material.Filled.School,
        LoanProductType.Emergency => Icons.Material.Filled.LocalHospital,
        _ => Icons.Material.Filled.AccountBalance
    };
}
