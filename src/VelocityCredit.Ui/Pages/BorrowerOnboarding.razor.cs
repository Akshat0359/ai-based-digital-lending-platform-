using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Components;
using VelocityCredit.ApiClient.Exceptions;
using VelocityCredit.ApiClient.Services;
using VelocityCredit.Contracts.Lending;
using VelocityCredit.Domain.Enums;

namespace VelocityCredit.Ui.Pages;

/// <summary>
/// KYC Onboarding wizard (Screen 6).
/// Step 0: Personal Info → Step 1: Identity → Step 2: Address → Step 3: Employment → Step 4: Review → Step 5: Done
/// </summary>
public partial class BorrowerOnboarding : ComponentBase
{
    internal static readonly string[] StepLabels =
        ["Personal", "Identity", "Address", "Employment", "Review", "Done"];

    private static readonly Regex PanRegex = new(@"^[A-Z]{5}[0-9]{4}[A-Z]$", RegexOptions.Compiled);

    private int currentStep;
    private bool isLoading = true;
    private bool isSubmitting;
    private bool hasExistingProfile;
    private BorrowerProfileDto? existingProfile;
    private string? errorMessage;
    private DateTime? dateOfBirthNullable;

    private readonly OnboardingModel model = new();

    [Inject]
    public IBorrowerApiClient BorrowerApiClient { get; set; } = default!;

    [Inject]
    public NavigationManager NavigationManager { get; set; } = default!;

    protected override async Task OnInitializedAsync()
    {
        try
        {
            var response = await BorrowerApiClient.GetProfileAsync();
            if (response.Success && response.Data is not null)
            {
                existingProfile = response.Data;
                hasExistingProfile = true;
            }
        }
        catch (ResourceNotFoundException)
        {
            // No profile yet — show the wizard.
        }
        catch (Exception ex)
        {
            errorMessage = $"Failed to check existing profile: {ex.Message}";
        }
        finally
        {
            isLoading = false;
        }
    }

    private bool IsPanValid => PanRegex.IsMatch(model.PanNumber);

    private string? PanValidationError =>
        string.IsNullOrWhiteSpace(model.PanNumber) ? null
        : IsPanValid ? null
        : "PAN must be 5 letters + 4 digits + 1 letter (e.g. ABCDE1234F)";

    private bool IsStep0Valid =>
        !string.IsNullOrWhiteSpace(model.FirstName) &&
        !string.IsNullOrWhiteSpace(model.LastName) &&
        dateOfBirthNullable.HasValue &&
        !string.IsNullOrWhiteSpace(model.PhoneNumber) &&
        !string.IsNullOrWhiteSpace(model.Email);

    private bool IsStep1Valid =>
        !string.IsNullOrWhiteSpace(model.PanNumber) &&
        IsPanValid &&
        !string.IsNullOrWhiteSpace(model.AadhaarNumber) &&
        model.AadhaarNumber.Length == 12;

    private bool IsStep2Valid =>
        !string.IsNullOrWhiteSpace(model.AddressLine1) &&
        !string.IsNullOrWhiteSpace(model.City) &&
        !string.IsNullOrWhiteSpace(model.State) &&
        !string.IsNullOrWhiteSpace(model.PinCode);

    private bool IsStep3Valid => model.MonthlyIncome > 0;

    private void GoToStep1()
    {
        if (!IsStep0Valid) return;
        model.DateOfBirth = DateOnly.FromDateTime(dateOfBirthNullable!.Value);
        currentStep = 1;
    }

    private void GoToStep2()
    {
        if (IsStep1Valid) currentStep = 2;
    }

    private void GoToStep3()
    {
        if (IsStep2Valid) currentStep = 3;
    }

    private void GoToReview()
    {
        if (IsStep3Valid) currentStep = 4;
    }

    private async Task SubmitAsync()
    {
        isSubmitting = true;
        errorMessage = null;

        try
        {
            var request = new CreateBorrowerProfileRequest
            {
                FirstName         = model.FirstName,
                LastName          = model.LastName,
                DateOfBirth       = model.DateOfBirth,
                Gender            = model.Gender,
                PanNumber         = model.PanNumber,
                AadhaarNumber     = model.AadhaarNumber,
                PhoneNumber       = model.PhoneNumber,
                Email             = model.Email,
                AddressLine1      = model.AddressLine1,
                AddressLine2      = model.AddressLine2,
                City              = model.City,
                State             = model.State,
                PinCode           = model.PinCode,
                EmploymentType    = model.EmploymentType,
                EmployerName      = model.EmployerName,
                MonthlyIncome     = model.MonthlyIncome,
                ExistingEmiAmount = model.ExistingEmiAmount,
            };

            var response = await BorrowerApiClient.CreateProfileAsync(request);

            if (response.Success)
            {
                currentStep = 5;
            }
            else
            {
                errorMessage = response.Message ?? "Profile creation failed. Please try again.";
            }
        }
        catch (ApiClient.Exceptions.ValidationException ex)
        {
            errorMessage = ex.Message;
        }
        catch (ConflictException)
        {
            currentStep = 5;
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

    internal sealed class OnboardingModel
    {
        public string FirstName { get; set; } = string.Empty;
        public string LastName { get; set; } = string.Empty;
        public DateOnly DateOfBirth { get; set; }
        public Gender Gender { get; set; } = Gender.Male;
        public string PanNumber { get; set; } = string.Empty;
        public string AadhaarNumber { get; set; } = string.Empty;
        public string PhoneNumber { get; set; } = string.Empty;
        public string Email { get; set; } = string.Empty;
        public string AddressLine1 { get; set; } = string.Empty;
        public string? AddressLine2 { get; set; }
        public string City { get; set; } = string.Empty;
        public string State { get; set; } = string.Empty;
        public string PinCode { get; set; } = string.Empty;
        public EmploymentType EmploymentType { get; set; } = EmploymentType.Salaried;
        public string? EmployerName { get; set; }
        public decimal MonthlyIncome { get; set; }
        public decimal ExistingEmiAmount { get; set; }
    }
}
