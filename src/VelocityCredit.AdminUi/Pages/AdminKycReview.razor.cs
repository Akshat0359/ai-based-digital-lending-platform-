using Microsoft.AspNetCore.Components;
using Microsoft.JSInterop;
using MudBlazor;
using VelocityCredit.AdminApiClient.Services;
using VelocityCredit.Contracts.Lending;
using VelocityCredit.Domain.Enums;

namespace VelocityCredit.AdminUi.Pages;

/// <summary>
/// Admin KYC review page — shows full borrower profile and lets an admin
/// verify or reject a submitted KYC.
/// Route: /admin/kyc/{BorrowerId}
/// </summary>
public partial class AdminKycReview : ComponentBase
{
    private BorrowerProfileDto? borrower;
    private bool isLoading = true;
    private bool isSubmitting;
    private string? errorMessage;
    private IReadOnlyList<DocumentDto> documents = [];
    private bool areDocumentsLoading;
    private readonly HashSet<Guid> downloadingDocumentIds = [];

    /// <summary>The borrower ID from the route.</summary>
    [Parameter]
    public Guid BorrowerId { get; set; }

    /// <summary>Gets or sets the admin borrowers API client.</summary>
    [Inject]
    public IAdminBorrowersApiClient AdminBorrowersApiClient { get; set; } = default!;

    /// <summary>Gets or sets the navigation manager.</summary>
    [Inject]
    public NavigationManager NavigationManager { get; set; } = default!;

    /// <summary>Gets or sets the dialog service.</summary>
    [Inject]
    public IDialogService DialogService { get; set; } = default!;

    /// <summary>Gets or sets the snackbar service.</summary>
    [Inject]
    public ISnackbar Snackbar { get; set; } = default!;

    /// <summary>Gets or sets the JavaScript runtime (used to stream downloaded bytes to the browser).</summary>
    [Inject]
    public IJSRuntime JS { get; set; } = default!;

    private bool IsTerminalState =>
        borrower?.KycStatus == KycStatus.Verified
        || borrower?.KycStatus == KycStatus.Rejected;

    /// <inheritdoc/>
    protected override async Task OnInitializedAsync() => await LoadAsync();

    /// <inheritdoc/>
    protected override async Task OnParametersSetAsync()
    {
        if (borrower is not null && borrower.Id != BorrowerId)
        {
            await LoadAsync();
        }
    }

    private async Task LoadAsync()
    {
        isLoading = true;
        errorMessage = null;

        try
        {
            var response = await AdminBorrowersApiClient.GetBorrowerAsync(BorrowerId);
            if (response is { Success: true, Data: not null })
            {
                borrower = response.Data;
            }
            else
            {
                errorMessage = response.Message ?? "Borrower not found.";
            }
        }
        catch (Exception ex)
        {
            errorMessage = $"Failed to load borrower: {ex.Message}";
        }
        finally
        {
            isLoading = false;
        }

        await LoadDocumentsAsync();
    }

    private async Task LoadDocumentsAsync()
    {
        areDocumentsLoading = true;
        try
        {
            var response = await AdminBorrowersApiClient.GetBorrowerDocumentsAsync(BorrowerId);
            documents = response is { Success: true, Data: not null }
                ? response.Data
                : [];
        }
        catch (Exception ex)
        {
            Snackbar.Add($"Failed to load KYC documents: {ex.Message}", Severity.Warning);
            documents = [];
        }
        finally
        {
            areDocumentsLoading = false;
            StateHasChanged();
        }
    }

    private async Task HandleViewDocument(DocumentDto document)
    {
        if (downloadingDocumentIds.Contains(document.Id))
            return;

        downloadingDocumentIds.Add(document.Id);
        StateHasChanged();

        try
        {
            var file = await AdminBorrowersApiClient.DownloadBorrowerDocumentAsync(
                BorrowerId, document.Id);

            var displayName = !string.IsNullOrWhiteSpace(file.FileName)
                ? file.FileName
                : document.FileName;

            var parameters = new DialogParameters<DocumentViewerDialog>
            {
                { x => x.FileName, displayName },
                { x => x.ContentType, file.ContentType },
                { x => x.Content, file.Content },
            };

            await DialogService.ShowAsync<DocumentViewerDialog>(
                displayName,
                parameters,
                new DialogOptions
                {
                    MaxWidth = MaxWidth.Large,
                    FullWidth = true,
                    CloseButton = true,
                    CloseOnEscapeKey = true,
                });
        }
        catch (Exception ex)
        {
            Snackbar.Add($"Failed to open document: {ex.Message}", Severity.Error);
        }
        finally
        {
            downloadingDocumentIds.Remove(document.Id);
            StateHasChanged();
        }
    }

    private async Task HandleDownloadDocument(DocumentDto document)
    {
        if (downloadingDocumentIds.Contains(document.Id))
            return;

        downloadingDocumentIds.Add(document.Id);
        StateHasChanged();

        try
        {
            var file = await AdminBorrowersApiClient.DownloadBorrowerDocumentAsync(
                BorrowerId, document.Id);

            var downloadName = !string.IsNullOrWhiteSpace(file.FileName)
                ? file.FileName
                : document.FileName;

            await JS.InvokeVoidAsync(
                "velocityCreditDownloads.saveAs",
                downloadName,
                file.ContentType,
                Convert.ToBase64String(file.Content));
        }
        catch (Exception ex)
        {
            Snackbar.Add($"Failed to download document: {ex.Message}", Severity.Error);
        }
        finally
        {
            downloadingDocumentIds.Remove(document.Id);
            StateHasChanged();
        }
    }

    private bool IsDownloading(Guid documentId) => downloadingDocumentIds.Contains(documentId);

    private void NavigateBack() => NavigationManager.NavigateTo("/admin/kyc");

    private async Task HandleVerify()
    {
        if (borrower is null || isSubmitting)
            return;

        var confirm = await DialogService.ShowMessageBox(
            "Verify KYC",
            $"Are you sure you want to mark {borrower.FirstName} {borrower.LastName}'s KYC as verified?",
            yesText: "Verify",
            cancelText: "Cancel");

        if (confirm != true)
            return;

        isSubmitting = true;
        StateHasChanged();
        try
        {
            var response = await AdminBorrowersApiClient.VerifyKycAsync(BorrowerId);
            if (response is { Success: true, Data: not null })
            {
                borrower = response.Data;
                Snackbar.Add("KYC verified successfully.", Severity.Success);
            }
            else
            {
                Snackbar.Add(response.Message ?? "Failed to verify KYC.", Severity.Error);
            }
        }
        catch (Exception ex)
        {
            Snackbar.Add($"Error verifying KYC: {ex.Message}", Severity.Error);
        }
        finally
        {
            isSubmitting = false;
            StateHasChanged();
        }
    }

    private async Task HandleReject()
    {
        if (borrower is null || isSubmitting)
            return;

        var parameters = new DialogParameters<RejectKycDialog>
        {
            { x => x.BorrowerName, $"{borrower.FirstName} {borrower.LastName}" }
        };

        var dialog = await DialogService.ShowAsync<RejectKycDialog>(
            "Reject KYC",
            parameters,
            new DialogOptions
            {
                MaxWidth = MaxWidth.Small,
                FullWidth = true,
                CloseButton = true
            });

        var result = await dialog.Result;
        if (result is null || result.Canceled)
            return;

        var reason = result.Data as string;
        if (string.IsNullOrWhiteSpace(reason))
            return;

        isSubmitting = true;
        StateHasChanged();
        try
        {
            var response = await AdminBorrowersApiClient.RejectKycAsync(
                BorrowerId, new RejectKycRequest { RejectionReason = reason });

            if (response is { Success: true, Data: not null })
            {
                borrower = response.Data;
                Snackbar.Add("KYC rejected.", Severity.Warning);
            }
            else
            {
                Snackbar.Add(response.Message ?? "Failed to reject KYC.", Severity.Error);
            }
        }
        catch (Exception ex)
        {
            Snackbar.Add($"Error rejecting KYC: {ex.Message}", Severity.Error);
        }
        finally
        {
            isSubmitting = false;
            StateHasChanged();
        }
    }

    internal static string FormatCurrency(decimal amount) => $"₹{amount:N2}";

    internal static string FormatFileSize(long bytes)
    {
        if (bytes < 1024) return $"{bytes} B";
        if (bytes < 1024 * 1024) return $"{bytes / 1024.0:N1} KB";
        return $"{bytes / (1024.0 * 1024.0):N2} MB";
    }

    internal static Color DocumentStatusColor(DocumentVerificationStatus status) => status switch
    {
        DocumentVerificationStatus.Verified => Color.Success,
        DocumentVerificationStatus.Rejected => Color.Error,
        _ => Color.Warning,
    };
}
