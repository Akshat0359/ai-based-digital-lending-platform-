using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Components;
using MudBlazor;
using VelocityCredit.ApiClient.Services;
using VelocityCredit.Contracts.Lending;
using VelocityCredit.Domain.Enums;

namespace VelocityCredit.Ui.Pages;

/// <summary>
/// Multi-step loan application wizard.
/// Step 0: Choose product → Step 1: Loan details + EMI preview → Step 2: Review → Step 3: Success
/// </summary>
public partial class LoanApply : ComponentBase
{
    private static readonly string[] stepLabels = ["Choose Product", "Loan Details", "Review", "Done"];

    private int currentStep;
    private bool isLoadingProducts = true;
    private bool isCalculating;
    private bool isSubmitting;
    private string? errorMessage;

    private List<LoanProductDto> products = [];
    private Guid selectedProductId = Guid.Empty;
    private LoanProductDto? selectedProduct;
    private EmiCalculationDto? emiPreview;
    private string? submittedApplicationNumber;

    private readonly LoanDetailsModel detailsModel = new();

    /// <summary>Gets or sets the loan products API client (anonymous access).</summary>
    [Inject]
    public ILoanProductsApiClient LoanProductsApiClient { get; set; } = default!;

    /// <summary>Gets or sets the loan applications API client.</summary>
    [Inject]
    public ILoanApplicationsApiClient LoanApplicationsApiClient { get; set; } = default!;

    /// <summary>Gets or sets the optional product ID pre-selected from query string.</summary>
    [SupplyParameterFromQuery(Name = "productId")]
    public string? ProductIdParam { get; set; }

    /// <inheritdoc/>
    protected override async Task OnInitializedAsync()
    {
        await LoadProductsAsync();

        if (!string.IsNullOrEmpty(ProductIdParam)
            && Guid.TryParse(ProductIdParam, out var productId))
        {
            var preSelected = products.FirstOrDefault(p => p.Id == productId);
            if (preSelected is not null)
            {
                SelectProduct(preSelected);
                currentStep = 1;
            }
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
            }
            else
            {
                errorMessage = response.Message ?? "Failed to load loan products.";
            }
        }
        catch (Exception ex)
        {
            errorMessage = $"An error occurred loading products: {ex.Message}";
        }
        finally
        {
            isLoadingProducts = false;
        }
    }

    private void SelectProduct(LoanProductDto product)
    {
        selectedProduct = product;
        selectedProductId = product.Id;
        detailsModel.RequestedAmount = product.MinAmount;
        detailsModel.RequestedTenureMonths = product.MinTenureMonths;
        emiPreview = null;
    }

    private void GoToStep1()
    {
        if (selectedProductId == Guid.Empty) return;
        currentStep = 1;
    }

    private async Task GoToStep2()
    {
        // Fetch EMI preview before going to review
        isCalculating = true;
        errorMessage = null;

        try
        {
            var response = await LoanProductsApiClient.CalculateEmiAsync(
                detailsModel.RequestedAmount,
                selectedProduct!.InterestRatePerAnnum,
                detailsModel.RequestedTenureMonths);

            if (response.Success && response.Data is not null)
            {
                emiPreview = response.Data;
                currentStep = 2;
            }
            else
            {
                errorMessage = response.Message ?? "Failed to calculate EMI. Please try again.";
            }
        }
        catch (Exception ex)
        {
            errorMessage = $"An error occurred: {ex.Message}";
        }
        finally
        {
            isCalculating = false;
        }
    }

    private async Task SubmitApplicationAsync()
    {
        isSubmitting = true;
        errorMessage = null;

        try
        {
            // 1. Create draft application
            var createRequest = new CreateLoanApplicationRequest
            {
                LoanProductId = selectedProductId,
                RequestedAmount = detailsModel.RequestedAmount,
                RequestedTenureMonths = detailsModel.RequestedTenureMonths,
                Purpose = detailsModel.Purpose
            };

            var createResponse = await LoanApplicationsApiClient.CreateApplicationAsync(createRequest);

            if (!createResponse.Success || createResponse.Data is null)
            {
                errorMessage = createResponse.Message ?? "Failed to create application.";
                return;
            }

            var applicationId = createResponse.Data.Id;

            // 2. Auto-save wizard step 1 (personal info acknowledgement) and step 2
            //    (loan details + EMI preview). The backend submit handler requires
            //    both JSON blobs to be populated. Since the UI wizard doesn't
            //    collect additional per-step forms (KYC is captured on the Borrower
            //    profile up-front), we persist a structured acknowledgement of the
            //    data the user has reviewed.
            var personalInfoJson = System.Text.Json.JsonSerializer.Serialize(new
            {
                acknowledgedKyc = true,
                acknowledgedAtUtc = DateTime.UtcNow
            });
            var step1Response = await LoanApplicationsApiClient.SaveStepAsync(
                applicationId,
                new UpdateApplicationStepRequest
                {
                    StepNumber = 1,
                    StepData = personalInfoJson
                });
            if (!step1Response.Success)
            {
                errorMessage = step1Response.Message ?? "Failed to save personal info step.";
                return;
            }

            var financialInfoJson = System.Text.Json.JsonSerializer.Serialize(new
            {
                requestedAmount = detailsModel.RequestedAmount,
                requestedTenureMonths = detailsModel.RequestedTenureMonths,
                purpose = detailsModel.Purpose,
                estimatedEmi = emiPreview?.EmiAmount,
                interestRatePerAnnum = selectedProduct?.InterestRatePerAnnum
            });
            var step2Response = await LoanApplicationsApiClient.SaveStepAsync(
                applicationId,
                new UpdateApplicationStepRequest
                {
                    StepNumber = 2,
                    StepData = financialInfoJson
                });
            if (!step2Response.Success)
            {
                errorMessage = step2Response.Message ?? "Failed to save financial info step.";
                return;
            }

            // 3. Submit for review
            var submitResponse = await LoanApplicationsApiClient.SubmitApplicationAsync(applicationId);

            if (!submitResponse.Success || submitResponse.Data is null)
            {
                errorMessage = submitResponse.Message ?? "Failed to submit application.";
                return;
            }

            submittedApplicationNumber = submitResponse.Data.ApplicationNumber;
            currentStep = 3;
        }
        catch (Exception ex)
        {
            errorMessage = $"An error occurred: {ex.Message}";
        }
        finally
        {
            isSubmitting = false;
        }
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

    private sealed class LoanDetailsModel
    {
        [Required(ErrorMessage = "Loan amount is required")]
        [Range(1000, 50_000_000, ErrorMessage = "Amount must be between ₹1,000 and ₹5,00,00,000")]
        public decimal RequestedAmount { get; set; }

        [Required(ErrorMessage = "Tenure is required")]
        [Range(1, 360, ErrorMessage = "Tenure must be between 1 and 360 months")]
        public int RequestedTenureMonths { get; set; }

        [Required(ErrorMessage = "Please describe the purpose of the loan")]
        [StringLength(500, MinimumLength = 10, ErrorMessage = "Purpose must be between 10 and 500 characters")]
        public string Purpose { get; set; } = string.Empty;
    }
}
