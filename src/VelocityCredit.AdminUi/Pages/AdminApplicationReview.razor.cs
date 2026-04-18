using Microsoft.AspNetCore.Components;
using Microsoft.JSInterop;
using MudBlazor;
using VelocityCredit.AdminApiClient.Services;
using VelocityCredit.Contracts.Admin;
using VelocityCredit.Contracts.Lending;
using VelocityCredit.Domain.Enums;

namespace VelocityCredit.AdminUi.Pages;

public partial class AdminApplicationReview : ComponentBase
{
    [Parameter] public Guid ApplicationId { get; set; }

    [Inject] public IAdminApplicationsApiClient AdminApplicationsApiClient { get; set; } = default!;
    [Inject] public NavigationManager NavigationManager { get; set; } = default!;
    [Inject] public ISnackbar Snackbar { get; set; } = default!;
    [Inject] public IDialogService DialogService { get; set; } = default!;
    [Inject] public IJSRuntime JS { get; set; } = default!;

    private ApplicationReviewDto? review;
    private bool isLoading = true;
    private bool isSubmitting;
    private string? errorMessage;
    private int activeTab;
    private readonly HashSet<Guid> downloadingDocumentIds = [];

    private bool IsAlreadyReviewed => review?.Application.CurrentStatus
        is ApplicationStatus.Approved
        or ApplicationStatus.Rejected
        or ApplicationStatus.Cancelled;

    protected override async Task OnParametersSetAsync()
    {
        await LoadReviewDataAsync();
    }

    private async Task LoadReviewDataAsync()
    {
        isLoading = true;
        errorMessage = null;

        try
        {
            var response = await AdminApplicationsApiClient.GetApplicationFullReviewAsync(ApplicationId);

            if (response is { Success: true, Data: not null })
            {
                review = response.Data;
            }
            else
            {
                errorMessage = response.Message ?? "Failed to load application review data.";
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

    private async Task HandleApprove()
    {
        var parameters = new DialogParameters<ApproveApplicationDialog>
        {
            { x => x.RequestedAmount, review!.Application.RequestedAmount },
            { x => x.TenureMonths, review.Application.TenureMonths }
        };

        var dialog = await DialogService.ShowAsync<ApproveApplicationDialog>(
            "Approve Application",
            parameters,
            new DialogOptions { MaxWidth = MaxWidth.Small, FullWidth = true, CloseButton = true });

        var result = await dialog.Result;
        if (result is null || result.Canceled) return;

        var data = result.Data as ApproveDialogResult;
        if (data is null) return;

        isSubmitting = true;
        StateHasChanged();

        try
        {
            var request = new ReviewApplicationRequest
            {
                Approve = true,
                Notes = data.Notes,
                ApprovedAmount = data.ApprovedAmount,
                ApprovedTenureMonths = data.ApprovedTenureMonths,
                ApprovalConditions = data.Conditions
            };

            var response = await AdminApplicationsApiClient.ReviewAsync(ApplicationId, request);

            if (response is { Success: true })
            {
                Snackbar.Add("Application approved successfully.", Severity.Success);
                await LoadReviewDataAsync();
            }
            else
            {
                Snackbar.Add(response.Message ?? "Failed to approve application.", Severity.Error);
            }
        }
        catch (Exception ex)
        {
            Snackbar.Add($"Error: {ex.Message}", Severity.Error);
        }
        finally
        {
            isSubmitting = false;
            StateHasChanged();
        }
    }

    private async Task HandleReject()
    {
        var parameters = new DialogParameters<RejectReasonDialog>
        {
            { x => x.ApplicationCount, 1 }
        };

        var dialog = await DialogService.ShowAsync<RejectReasonDialog>(
            "Reject Application",
            parameters,
            new DialogOptions { MaxWidth = MaxWidth.Small, FullWidth = true, CloseButton = true });

        var result = await dialog.Result;
        if (result is null || result.Canceled) return;

        var reason = result.Data as string;
        if (string.IsNullOrWhiteSpace(reason)) return;

        isSubmitting = true;
        StateHasChanged();

        try
        {
            var request = new ReviewApplicationRequest
            {
                Approve = false,
                RejectionReason = reason,
                Notes = reason
            };

            var response = await AdminApplicationsApiClient.ReviewAsync(ApplicationId, request);

            if (response is { Success: true })
            {
                Snackbar.Add("Application rejected.", Severity.Warning);
                await LoadReviewDataAsync();
            }
            else
            {
                Snackbar.Add(response.Message ?? "Failed to reject application.", Severity.Error);
            }
        }
        catch (Exception ex)
        {
            Snackbar.Add($"Error: {ex.Message}", Severity.Error);
        }
        finally
        {
            isSubmitting = false;
            StateHasChanged();
        }
    }

    private async Task HandleRequestInfo()
    {
        var dialog = await DialogService.ShowAsync<RequestInfoDialog>(
            "Request Additional Information",
            new DialogOptions { MaxWidth = MaxWidth.Small, FullWidth = true, CloseButton = true });

        var result = await dialog.Result;
        if (result is null || result.Canceled) return;

        var data = result.Data as RequestInfoDialogResult;
        if (data is null) return;

        isSubmitting = true;
        StateHasChanged();

        try
        {
            var request = new RequestInfoRequest
            {
                RequestedDocumentTypes = data.DocumentTypes,
                Message = data.Message,
                ResponseDeadlineDays = data.DeadlineDays
            };

            var response = await AdminApplicationsApiClient.RequestInfoAsync(ApplicationId, request);

            if (response is { Success: true })
            {
                Snackbar.Add("Information request sent to applicant.", Severity.Info);
                await LoadReviewDataAsync();
            }
            else
            {
                Snackbar.Add(response.Message ?? "Failed to send information request.", Severity.Error);
            }
        }
        catch (Exception ex)
        {
            Snackbar.Add($"Error: {ex.Message}", Severity.Error);
        }
        finally
        {
            isSubmitting = false;
            StateHasChanged();
        }
    }

    private void NavigateBack() => NavigationManager.NavigateTo("/admin/applications");

    private async Task HandleViewDocument(ApplicationDocumentDto document)
    {
        if (downloadingDocumentIds.Contains(document.Id))
            return;

        downloadingDocumentIds.Add(document.Id);
        StateHasChanged();

        try
        {
            var file = await AdminApplicationsApiClient.DownloadDocumentAsync(
                ApplicationId, document.Id);

            var displayName = !string.IsNullOrWhiteSpace(file.FileName)
                ? file.FileName
                : $"{document.DocumentType}-{document.Id}";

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

    private async Task HandleDownloadDocument(ApplicationDocumentDto document)
    {
        if (downloadingDocumentIds.Contains(document.Id))
            return;

        downloadingDocumentIds.Add(document.Id);
        StateHasChanged();

        try
        {
            var file = await AdminApplicationsApiClient.DownloadDocumentAsync(
                ApplicationId, document.Id);

            var downloadName = !string.IsNullOrWhiteSpace(file.FileName)
                ? file.FileName
                : $"{document.DocumentType}-{document.Id}";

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

    private bool IsDownloadingDocument(Guid documentId) => downloadingDocumentIds.Contains(documentId);

    // ── Helpers ──

    private static string FormatCurrency(decimal? amount) =>
        amount is null ? "—" : amount.Value switch
        {
            >= 1_00_00_000m => $"₹{amount.Value / 1_00_00_000m:F2} Cr",
            >= 1_00_000m => $"₹{amount.Value / 1_00_000m:F2} L",
            _ => $"₹{amount.Value:N0}"
        };

    private static string FormatCurrency(decimal amount) => amount switch
    {
        >= 1_00_00_000m => $"₹{amount / 1_00_00_000m:F2} Cr",
        >= 1_00_000m => $"₹{amount / 1_00_000m:F2} L",
        _ => $"₹{amount:N0}"
    };

    private Severity GetReviewedAlertSeverity() => review?.Application.CurrentStatus switch
    {
        ApplicationStatus.Approved => Severity.Success,
        ApplicationStatus.Rejected => Severity.Error,
        ApplicationStatus.Cancelled => Severity.Warning,
        _ => Severity.Info
    };

    internal static Color GetStatusColor(ApplicationStatus status) => status switch
    {
        ApplicationStatus.Draft => Color.Default,
        ApplicationStatus.Submitted => Color.Info,
        ApplicationStatus.UnderReview => Color.Primary,
        ApplicationStatus.Approved => Color.Success,
        ApplicationStatus.Rejected => Color.Error,
        ApplicationStatus.Cancelled => Color.Warning,
        ApplicationStatus.Expired => Color.Secondary,
        _ => Color.Default
    };

    internal static Color GetRiskLevelColor(RiskLevel? level) => level switch
    {
        RiskLevel.Low => Color.Success,
        RiskLevel.Medium => Color.Warning,
        RiskLevel.High => Color.Error,
        RiskLevel.VeryHigh => Color.Dark,
        _ => Color.Default
    };

    internal static Color GetKycStatusColor(KycStatus status) => status switch
    {
        KycStatus.Verified => Color.Success,
        KycStatus.Submitted => Color.Info,
        KycStatus.Pending => Color.Warning,
        KycStatus.Rejected => Color.Error,
        _ => Color.Default
    };

    internal static Color GetDocStatusColor(DocumentVerificationStatus status) => status switch
    {
        DocumentVerificationStatus.Verified => Color.Success,
        DocumentVerificationStatus.Pending => Color.Warning,
        DocumentVerificationStatus.Rejected => Color.Error,
        _ => Color.Default
    };

    internal static string GetDocStatusIcon(DocumentVerificationStatus status) => status switch
    {
        DocumentVerificationStatus.Verified => Icons.Material.Filled.CheckCircle,
        DocumentVerificationStatus.Pending => Icons.Material.Filled.HourglassEmpty,
        DocumentVerificationStatus.Rejected => Icons.Material.Filled.Cancel,
        _ => Icons.Material.Filled.Help
    };

    private static Color GetDtiColor(decimal? dti) => dti switch
    {
        null => Color.Default,
        < 30m => Color.Success,
        < 45m => Color.Warning,
        _ => Color.Error
    };

    private static Color GetDefaultProbColor(decimal probability) => probability switch
    {
        < 0.15m => Color.Success,
        < 0.35m => Color.Warning,
        _ => Color.Error
    };
}

public sealed class ApproveDialogResult
{
    public decimal? ApprovedAmount { get; init; }
    public int? ApprovedTenureMonths { get; init; }
    public string? Conditions { get; init; }
    public string? Notes { get; init; }
}

public sealed class RequestInfoDialogResult
{
    public List<string> DocumentTypes { get; init; } = [];
    public string? Message { get; init; }
    public int DeadlineDays { get; init; } = 7;
}
