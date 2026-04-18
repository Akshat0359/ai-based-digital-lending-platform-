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
    private byte[]? panCardBytes;
    private byte[]? aadhaarBytes;
    private string? panFileError;
    private string? aadhaarFileError;
    private bool isReadingPanFile;
    private bool isReadingAadhaarFile;

    // Cached after a successful CreateProfileAsync so a retry (e.g. after a
    // document upload failure) does not re-create the profile and hit a 409.
    private Guid? createdBorrowerId;
    private bool panUploaded;
    private bool aadhaarUploaded;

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

                // If the user already created a profile but their KYC is still
                // Pending or was Rejected, jump them directly to the Documents
                // step so they can finish uploading and submit for review. Without
                // this branch these users get stuck on an "already complete"
                // summary with no way to trigger SubmitKyc — which keeps the
                // admin KYC queue empty even though onboarding "looks" done.
                if (existingProfile.KycStatus is KycStatus.Pending or KycStatus.Rejected)
                {
                    createdBorrowerId = existingProfile.Id;
                    HydrateModelFromProfile(existingProfile);
                    currentStep = 4; // Documents
                }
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

    /// <summary>
    /// True when the user already has a borrower profile and their KYC has been
    /// submitted or verified — i.e. there is nothing left for them to do in the
    /// wizard. Users whose KYC is still <see cref="KycStatus.Pending"/> or was
    /// <see cref="KycStatus.Rejected"/> are routed into the wizard instead.
    /// </summary>
    private bool ShowExistingProfileSummary =>
        hasExistingProfile
        && existingProfile is not null
        && existingProfile.KycStatus is KycStatus.Submitted or KycStatus.Verified;

    /// <summary>
    /// Copies the saved profile values onto the form model so that the Review
    /// step can render sensible values when a user resumes onboarding mid-way
    /// (profile already exists but KYC is still Pending / was Rejected).
    /// </summary>
    private void HydrateModelFromProfile(BorrowerProfileDto profile)
    {
        model.FirstName         = profile.FirstName;
        model.LastName          = profile.LastName;
        model.DateOfBirth       = profile.DateOfBirth;
        model.Gender            = profile.Gender;
        model.PanNumber         = profile.PanNumber;
        model.PhoneNumber       = profile.PhoneNumber;
        model.Email             = profile.Email;
        model.AddressLine1      = profile.AddressLine1;
        model.AddressLine2      = profile.AddressLine2;
        model.City              = profile.City;
        model.State             = profile.State;
        model.PinCode           = profile.PinCode;
        model.EmploymentType    = profile.EmploymentType;
        model.EmployerName      = profile.EmployerName;
        model.MonthlyIncome     = profile.MonthlyIncome;
        model.ExistingEmiAmount = profile.ExistingEmiAmount;
        dateOfBirthNullable     = profile.DateOfBirth.ToDateTime(TimeOnly.MinValue);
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
        panCardBytes is not null &&
        aadhaarBytes is not null &&
        panFileError is null &&
        aadhaarFileError is null &&
        !isReadingPanFile &&
        !isReadingAadhaarFile;

    /// <summary>
    /// Last four digits of the borrower's Aadhaar number to display on the
    /// Review step. Falls back to the saved profile's
    /// <c>AadhaarLastFourDigits</c> when the form model wasn't populated with a
    /// full Aadhaar — e.g. on the resume-onboarding flow, where we only have
    /// the masked value back from the API. Always returns a string of length
    /// &lt;= 4 so the caller can render it directly without a substring.
    /// </summary>
    private string AadhaarLastFourForReview
    {
        get
        {
            var aadhaar = model.AadhaarNumber;
            if (!string.IsNullOrEmpty(aadhaar) && aadhaar.Length >= 4)
                return aadhaar[^4..];
            return existingProfile?.AadhaarLastFourDigits ?? string.Empty;
        }
    }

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

    private async Task OnPanFileSelected(IBrowserFile? file)
    {
        panFileError = ValidateFile(file);
        if (panFileError is not null || file is null)
        {
            panCardFile = null;
            panCardBytes = null;
            panUploaded = false;
            return;
        }

        // Buffer the file bytes immediately. Blazor WebAssembly only holds the
        // JS-side file reference while the originating <InputFile> is mounted;
        // once the user moves past the Documents step the MudFileUpload
        // re-renders and file.OpenReadStream() throws
        // "Cannot read properties of null (reading '_blazorFilesById')".
        isReadingPanFile = true;
        try
        {
            panCardBytes = await ReadBrowserFileAsync(file);
            panCardFile = file;
            panUploaded = false;
        }
        catch (Exception ex)
        {
            panFileError = $"Could not read the selected file: {ex.Message}";
            panCardFile = null;
            panCardBytes = null;
        }
        finally
        {
            isReadingPanFile = false;
        }
    }

    private async Task OnAadhaarFileSelected(IBrowserFile? file)
    {
        aadhaarFileError = ValidateFile(file);
        if (aadhaarFileError is not null || file is null)
        {
            aadhaarFile = null;
            aadhaarBytes = null;
            aadhaarUploaded = false;
            return;
        }

        isReadingAadhaarFile = true;
        try
        {
            aadhaarBytes = await ReadBrowserFileAsync(file);
            aadhaarFile = file;
            aadhaarUploaded = false;
        }
        catch (Exception ex)
        {
            aadhaarFileError = $"Could not read the selected file: {ex.Message}";
            aadhaarFile = null;
            aadhaarBytes = null;
        }
        finally
        {
            isReadingAadhaarFile = false;
        }
    }

    private static async Task<byte[]> ReadBrowserFileAsync(IBrowserFile file)
    {
        await using var source = file.OpenReadStream(MaxFileSizeBytes);
        using var buffer = new MemoryStream();
        await source.CopyToAsync(buffer);
        return buffer.ToArray();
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

        // Accept when the content type is a known allowed MIME type…
        if (AllowedContentTypes.Contains(file.ContentType, StringComparer.OrdinalIgnoreCase))
        {
            return null;
        }

        // …or when the browser reports a blank/generic content type but the
        // file extension is one we support. Some browsers / Blazor WebAssembly
        // environments don't populate IBrowserFile.ContentType for PDF/JPEG/PNG.
        if ((string.IsNullOrWhiteSpace(file.ContentType) ||
             string.Equals(file.ContentType, "application/octet-stream", StringComparison.OrdinalIgnoreCase))
            && GetContentTypeFromFileName(file.Name) is not null)
        {
            return null;
        }

        return $"File type \"{file.ContentType}\" is not allowed. Use PDF, JPEG, or PNG.";
    }

    /// <summary>
    /// Maps a file extension to one of the MIME types the backend accepts
    /// (<c>application/pdf</c>, <c>image/jpeg</c>, <c>image/png</c>).
    /// Returns <c>null</c> if the extension is not one of the allowed types.
    /// </summary>
    private static string? GetContentTypeFromFileName(string fileName)
    {
        var extension = System.IO.Path.GetExtension(fileName);
        return extension.ToLowerInvariant() switch
        {
            ".pdf" => "application/pdf",
            ".jpg" or ".jpeg" => "image/jpeg",
            ".png" => "image/png",
            _ => null,
        };
    }

    /// <summary>
    /// Returns the best MIME type to send to the server: either the browser-reported
    /// content type (if it is one the backend allows) or one inferred from the
    /// file extension. Falls back to <c>application/octet-stream</c> only as a last
    /// resort — the server will then reject the upload with a clear message.
    /// </summary>
    private static string ResolveUploadContentType(IBrowserFile file)
    {
        if (!string.IsNullOrWhiteSpace(file.ContentType) &&
            AllowedContentTypes.Contains(file.ContentType, StringComparer.OrdinalIgnoreCase))
        {
            return file.ContentType;
        }

        return GetContentTypeFromFileName(file.Name) ?? "application/octet-stream";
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
            // If a previous submit already created the profile (but the document
            // upload failed), reuse that borrower id instead of creating the
            // profile again — otherwise the server returns 409 Conflict.
            var borrowerId = createdBorrowerId;

            if (borrowerId is null)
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

                try
                {
                    var response = await BorrowerApiClient.CreateProfileAsync(request);
                    if (!response.Success || response.Data is null)
                    {
                        errorMessage = response.Message ?? "Profile creation failed. Please try again.";
                        return;
                    }

                    borrowerId = response.Data.Id;
                }
                catch (ConflictException)
                {
                    // A profile already exists for this user — fetch it so we can
                    // still attach the KYC documents to the correct borrower id.
                    borrowerId = await TryGetExistingBorrowerIdAsync();
                    if (borrowerId is null)
                    {
                        errorMessage = "A borrower profile already exists for this account, but it could not be loaded. Please refresh the page and try again.";
                        return;
                    }
                }

                createdBorrowerId = borrowerId;
            }

            var uploadError = await UploadKycDocumentsAsync(borrowerId.Value);
            if (uploadError is not null)
            {
                errorMessage = uploadError;
                return;
            }

            // Transition KYC status from Pending → Submitted so the admin queue
            // can pick this borrower up. Without this call the admin KYC review
            // page keeps showing "Borrower has not yet submitted their KYC
            // documents", even though the files have been uploaded.
            var submitError = await SubmitKycForReviewAsync();
            if (submitError is not null)
            {
                errorMessage = submitError;
                return;
            }

            currentStep = 6;
        }
        catch (ApiClient.Exceptions.ValidationException ex)
        {
            errorMessage = ex.Message;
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

    private async Task<Guid?> TryGetExistingBorrowerIdAsync()
    {
        try
        {
            var profile = await BorrowerApiClient.GetProfileAsync();
            return profile.Success && profile.Data is not null ? profile.Data.Id : null;
        }
        catch (ResourceNotFoundException)
        {
            return null;
        }
        catch
        {
            return null;
        }
    }

    /// <summary>
    /// Transitions the borrower's KYC from Pending (or Rejected, on resubmission)
    /// to Submitted so the admin KYC queue can pick this borrower up for review.
    /// Idempotent: if KYC is already Submitted or Verified, no error is raised.
    /// </summary>
    /// <remarks>
    /// <see cref="IBorrowerApiClient.SubmitKycAsync"/> throws
    /// <see cref="ApiClient.Exceptions.ValidationException"/> on HTTP 400 — so
    /// we only need a success / exception path here, not a
    /// <c>response.Success == false</c> branch.
    /// </remarks>
    private async Task<string?> SubmitKycForReviewAsync()
    {
        // If the freshest profile we have shows KYC is past Pending/Rejected,
        // skip the call so idempotent retries (e.g. after a transient upload
        // failure) don't hit a 400 for a legitimate already-submitted state.
        var profile = existingProfile ?? await TryGetLatestProfileAsync();
        if (profile is not null &&
            profile.KycStatus is KycStatus.Submitted or KycStatus.Verified)
        {
            return null;
        }

        try
        {
            var response = await BorrowerApiClient.SubmitKycAsync();
            existingProfile = response.Data ?? existingProfile;
            return null;
        }
        catch (ApiClient.Exceptions.ValidationException ex)
        {
            // The only validation error we treat as idempotent is the domain's
            // "cannot submit KYC from status X" — i.e. another tab / retry
            // already moved the borrower past Pending.
            if (ex.Message.Contains("Cannot submit KYC", StringComparison.OrdinalIgnoreCase))
                return null;

            return $"Documents were uploaded, but submitting KYC for review failed: {ex.Message}";
        }
        catch (Exception ex)
        {
            return $"Documents were uploaded, but submitting KYC for review failed: {ex.Message}";
        }
    }

    private async Task<BorrowerProfileDto?> TryGetLatestProfileAsync()
    {
        try
        {
            var response = await BorrowerApiClient.GetProfileAsync();
            return response.Success ? response.Data : null;
        }
        catch
        {
            return null;
        }
    }

    private async Task<string?> UploadKycDocumentsAsync(Guid borrowerId)
    {
        if (!panUploaded)
        {
            var panResult = await UploadSingleDocumentAsync(
                borrowerId, DocumentType.PanCard, panCardFile!, panCardBytes!);
            if (panResult is not null)
            {
                return $"Profile was created, but uploading the PAN card failed: {panResult}";
            }
            panUploaded = true;
        }

        if (!aadhaarUploaded)
        {
            var aadhaarResult = await UploadSingleDocumentAsync(
                borrowerId, DocumentType.Aadhaar, aadhaarFile!, aadhaarBytes!);
            if (aadhaarResult is not null)
            {
                return $"Profile was created, but uploading the Aadhaar card failed: {aadhaarResult}";
            }
            aadhaarUploaded = true;
        }

        return null;
    }

    private async Task<string?> UploadSingleDocumentAsync(
        Guid borrowerId, DocumentType documentType, IBrowserFile file, byte[] fileBytes)
    {
        try
        {
            // Upload from the pre-buffered bytes so we don't depend on the
            // original <InputFile>/MudFileUpload component still being mounted.
            using var stream = new MemoryStream(fileBytes, writable: false);
            var contentType = ResolveUploadContentType(file);

            var response = await DocumentsApiClient.UploadDocumentAsync(
                borrowerId,
                DocumentOwnerType.Borrower,
                documentType,
                stream,
                file.Name,
                contentType);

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
