using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Forms;
using VelocityCredit.ApiClient.Exceptions;
using VelocityCredit.ApiClient.Services;
using VelocityCredit.Contracts.Lending;
using VelocityCredit.Domain.Enums;

namespace VelocityCredit.Ui.Pages;

/// <summary>
/// KYC Onboarding wizard (Screen 6).
/// Step 0: Personal Info → Step 1: Identity → Step 2: Address → Step 3: Employment →
/// Step 4: Documents → Step 5: Review → Step 6: Done
/// </summary>
public partial class BorrowerOnboarding : ComponentBase
{
    internal static readonly string[] StepLabels =
        ["Personal", "Identity", "Address", "Employment", "Documents", "Review", "Done"];

    private static readonly Regex PanRegex = new(@"^[A-Z]{5}[0-9]{4}[A-Z]$", RegexOptions.Compiled);

    private const long MaxFileSizeBytes = 5 * 1024 * 1024; // 5 MB — matches backend limit
    private const string AcceptedFileTypes = ".pdf,.jpg,.jpeg,.png,application/pdf,image/jpeg,image/png";

    private static readonly string[] AllowedContentTypes =
        ["application/pdf", "image/jpeg", "image/png"];

    private int currentStep;
    private bool isLoading = true;
    private bool isSubmitting;
    private bool hasExistingProfile;
    private BorrowerProfileDto? existingProfile;
    private string? errorMessage;
    private DateTime? dateOfBirthNullable;

    private IBrowserFile? panCardFile;
    private IBrowserFile? aadhaarFile;
    private string? panFileError;
    private string? aadhaarFileError;

    private readonly OnboardingModel model = new();

    [Inject]
    public IBorrowerApiClient BorrowerApiClient { get; set; } = default!;

    [Inject]
    public IDocumentsApiClient DocumentsApiClient { get; set; } = default!;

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

    private bool IsStep4Valid =>
        panCardFile is not null &&
        aadhaarFile is not null &&
        panFileError is null &&
        aadhaarFileError is null;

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

    private void GoToStep4()
    {
        if (IsStep3Valid) currentStep = 4;
    }

    private void GoToReview()
    {
        if (IsStep4Valid) currentStep = 5;
    }

    private void OnPanFileSelected(IBrowserFile? file)
    {
        panFileError = ValidateFile(file);
        panCardFile = panFileError is null ? file : null;
    }

    private void OnAadhaarFileSelected(IBrowserFile? file)
    {
        aadhaarFileError = ValidateFile(file);
        aadhaarFile = aadhaarFileError is null ? file : null;
    }

    private static string? ValidateFile(IBrowserFile? file)
    {
        if (file is null)
        {
            return null;
        }

        if (file.Size > MaxFileSizeBytes)
        {
            return $"File \"{file.Name}\" exceeds the 5 MB limit ({FormatFileSize(file.Size)}).";
        }

        if (!AllowedContentTypes.Contains(file.ContentType, StringComparer.OrdinalIgnoreCase))
        {
            return $"File type \"{file.ContentType}\" is not allowed. Use PDF, JPEG, or PNG.";
        }

        return null;
    }

    private static string FormatFileSize(long bytes)
    {
        if (bytes < 1024) return $"{bytes} B";
        if (bytes < 1024 * 1024) return $"{bytes / 1024.0:N1} KB";
        return $"{bytes / (1024.0 * 1024.0):N2} MB";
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

            if (!response.Success || response.Data is null)
            {
                errorMessage = response.Message ?? "Profile creation failed. Please try again.";
                return;
            }

            var borrowerId = response.Data.Id;

            var uploadError = await UploadKycDocumentsAsync(borrowerId);
            if (uploadError is not null)
            {
                errorMessage = uploadError;
                return;
            }

            currentStep = 6;
        }
        catch (ApiClient.Exceptions.ValidationException ex)
        {
            errorMessage = ex.Message;
        }
        catch (ConflictException)
        {
            currentStep = 6;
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

    private async Task<string?> UploadKycDocumentsAsync(Guid borrowerId)
    {
        var panResult = await UploadSingleDocumentAsync(borrowerId, DocumentType.PanCard, panCardFile!);
        if (panResult is not null)
        {
            return $"Profile was created, but uploading the PAN card failed: {panResult}";
        }

        var aadhaarResult = await UploadSingleDocumentAsync(borrowerId, DocumentType.Aadhaar, aadhaarFile!);
        if (aadhaarResult is not null)
        {
            return $"Profile was created, but uploading the Aadhaar document failed: {aadhaarResult}";
        }

        return null;
    }

    private async Task<string?> UploadSingleDocumentAsync(
        Guid borrowerId, DocumentType documentType, IBrowserFile file)
    {
        try
        {
            await using var stream = file.OpenReadStream(MaxFileSizeBytes);
            var response = await DocumentsApiClient.UploadDocumentAsync(
                borrowerId,
                DocumentOwnerType.Borrower,
                documentType,
                stream,
                file.Name,
                string.IsNullOrWhiteSpace(file.ContentType) ? "application/octet-stream" : file.ContentType);

            return response.Success ? null : (response.Message ?? "Upload failed.");
        }
        catch (Exception ex)
        {
            return ex.Message;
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
