using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Forms;
using MudBlazor;
using VelocityCredit.ApiClient.Services;
using VelocityCredit.Contracts.Analytics;
using VelocityCredit.Domain.Enums;

namespace VelocityCredit.Ui.Pages;

/// <summary>
/// Bank statement upload page with drag-and-drop support and previous upload history.
/// Route: /analytics/upload
/// </summary>
public partial class UploadTransactionLog : ComponentBase
{
    private const long MaxFileSizeBytes = 10 * 1024 * 1024; // 10 MB

    private static readonly string[] Banks =
    [
        "SBI",
        "HDFC Bank",
        "ICICI Bank",
        "Axis Bank",
        "Kotak Mahindra Bank",
        "Punjab National Bank",
        "Bank of Baroda",
        "Yes Bank",
        "IndusInd Bank",
        "Other"
    ];

    private IBrowserFile? selectedFile;
    private string? selectedBank;
    private bool isUploading;
    private bool isLoading = true;
    private string? errorMessage;
    private List<TransactionLogSummaryDto> uploads = [];

    /// <summary>Gets or sets the analytics API client.</summary>
    [Inject]
    public IAnalyticsApiClient AnalyticsApiClient { get; set; } = default!;

    /// <summary>Gets or sets the navigation manager.</summary>
    [Inject]
    public NavigationManager NavigationManager { get; set; } = default!;

    /// <summary>Gets or sets the snackbar service.</summary>
    [Inject]
    public ISnackbar Snackbar { get; set; } = default!;

    /// <inheritdoc/>
    protected override async Task OnInitializedAsync() => await LoadUploadsAsync();

    private void OnFileSelected(IBrowserFile file)
    {
        errorMessage = null;

        if (file.Size > MaxFileSizeBytes)
        {
            errorMessage = $"File \"{file.Name}\" exceeds the 10 MB limit ({FormatFileSize(file.Size)}).";
            selectedFile = null;
            return;
        }

        selectedFile = file;
    }

    private async Task HandleUploadAsync()
    {
        if (selectedFile is null)
        {
            return;
        }

        isUploading = true;
        errorMessage = null;

        try
        {
            await using var stream = selectedFile.OpenReadStream(MaxFileSizeBytes);

            var response = await AnalyticsApiClient.UploadStatementAsync(
                stream,
                selectedFile.Name,
                selectedBank);

            if (response.Success)
            {
                Snackbar.Add("Statement uploaded successfully! Processing will begin shortly.", Severity.Success);
                selectedFile = null;
                selectedBank = null;
                await LoadUploadsAsync();
            }
            else
            {
                // Surface the underlying server-side detail (validation messages,
                // timeout reason, network error) so users/operators can diagnose
                // failures instead of seeing only a generic message.
                var detail = response.Errors is { } errors && errors.Any()
                    ? string.Join("; ", errors)
                    : null;

                var snackbarMessage = string.IsNullOrWhiteSpace(detail)
                    ? response.Message ?? "Upload failed. Please try again."
                    : $"{response.Message ?? "Upload failed."} ({detail})";

                errorMessage = snackbarMessage;
                Snackbar.Add(snackbarMessage, Severity.Error);
            }
        }
        catch (TaskCanceledException ex)
        {
            // The upload pipeline is fully synchronous (parse, GPT categorize,
            // AI orchestration). For larger statements this can exceed the API
            // client's HttpClient.Timeout. Make that situation explicit so the
            // user knows to check the "Recent Uploads" list — the upload may
            // still have been persisted on the server.
            errorMessage =
                "Upload is taking longer than expected and the request timed out. " +
                "The statement may still be processing — refresh the Recent Uploads list in a few moments.";
            Snackbar.Add(errorMessage, Severity.Warning);
            Console.Error.WriteLine($"[UploadTransactionLog] Timeout: {ex}");
        }
        catch (Exception ex)
        {
            errorMessage = $"Upload error: {ex.GetType().Name}: {ex.Message}";
            Snackbar.Add(errorMessage, Severity.Error);
            Console.Error.WriteLine($"[UploadTransactionLog] Unexpected error: {ex}");
        }
        finally
        {
            isUploading = false;
        }
    }

    private async Task LoadUploadsAsync()
    {
        isLoading = true;

        try
        {
            var response = await AnalyticsApiClient.GetTransactionLogsAsync();

            if (response.Success && response.Data is not null)
            {
                uploads = [.. response.Data.Items.OrderByDescending(u => u.CreatedAtUtc)];
            }
        }
        catch (Exception ex)
        {
            Snackbar.Add($"Failed to load previous uploads: {ex.Message}", Severity.Warning);
        }
        finally
        {
            isLoading = false;
        }
    }

    private static Color GetParseStatusColor(ParseStatus status) => status switch
    {
        ParseStatus.Parsed => Color.Success,
        ParseStatus.Parsing => Color.Warning,
        ParseStatus.Failed => Color.Error,
        ParseStatus.Pending => Color.Info,
        ParseStatus.PartiallyParsed => Color.Warning,
        _ => Color.Default
    };

    private static string FormatFileSize(long bytes) => bytes switch
    {
        < 1024 => $"{bytes} B",
        < 1024 * 1024 => $"{bytes / 1024.0:F1} KB",
        _ => $"{bytes / (1024.0 * 1024.0):F1} MB"
    };
}
