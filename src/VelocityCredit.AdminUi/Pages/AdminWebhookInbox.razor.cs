using Microsoft.AspNetCore.Components;
using MudBlazor;
using VelocityCredit.AdminApiClient.Services;
using VelocityCredit.Contracts.Payments;
using VelocityCredit.Domain.Enums;

namespace VelocityCredit.AdminUi.Pages;

/// <summary>
/// Admin Razorpay webhook inbox screen. Lists inbound webhook events with
/// status filtering, retry, and force-resolve actions. Phase 03 §23.2.
/// </summary>
public partial class AdminWebhookInbox : ComponentBase, IDisposable
{
    private List<WebhookEventSummaryDto> events = new();
    private bool isLoading;
    private string? errorMessage;
    private WebhookEventStatus? statusFilter;
    private string? eventTypeFilter;
    private System.Threading.CancellationTokenSource? _cts;

    [Inject] public IAdminWebhooksApiClient WebhooksClient { get; set; } = default!;
    [Inject] public ISnackbar Snackbar { get; set; } = default!;

    protected override async Task OnInitializedAsync() => await LoadAsync();

    private async Task LoadAsync()
    {
        _cts?.Cancel();
        _cts = new System.Threading.CancellationTokenSource();
        isLoading = true;
        errorMessage = null;
        try
        {
            var response = await WebhooksClient.ListAsync(
                status: statusFilter,
                eventType: string.IsNullOrWhiteSpace(eventTypeFilter) ? null : eventTypeFilter,
                pageNumber: 1,
                pageSize: 100,
                cancellationToken: _cts.Token);

            if (response.Success && response.Data is not null)
            {
                events = response.Data.Items?.ToList() ?? new();
            }
            else
            {
                errorMessage = response.Message ?? "Failed to load webhook events.";
            }
        }
        catch (OperationCanceledException) { /* superseded */ }
        catch (Exception ex)
        {
            errorMessage = $"Failed to load webhook events: {ex.Message}";
        }
        finally
        {
            isLoading = false;
            StateHasChanged();
        }
    }

    private Task ReloadAsync() => LoadAsync();

    private async Task OnStatusChanged(WebhookEventStatus? value)
    {
        statusFilter = value;
        await LoadAsync();
    }

    private async Task OnEventTypeChanged(string? value)
    {
        eventTypeFilter = value;
        await LoadAsync();
    }

    private async Task RetryAsync(Guid id)
    {
        try
        {
            var r = await WebhooksClient.RetryAsync(id);
            if (r.Success)
            {
                Snackbar.Add("Retry triggered.", Severity.Success);
                await LoadAsync();
            }
            else
            {
                Snackbar.Add(r.Message ?? "Retry failed.", Severity.Error);
            }
        }
        catch (Exception ex)
        {
            Snackbar.Add($"Retry failed: {ex.Message}", Severity.Error);
        }
    }

    private async Task ResolveAsync(Guid id)
    {
        try
        {
            var r = await WebhooksClient.ResolveAsync(id, "Force-resolved by admin via inbox screen.");
            if (r.Success)
            {
                Snackbar.Add("Marked resolved.", Severity.Success);
                await LoadAsync();
            }
            else
            {
                Snackbar.Add(r.Message ?? "Resolve failed.", Severity.Error);
            }
        }
        catch (Exception ex)
        {
            Snackbar.Add($"Resolve failed: {ex.Message}", Severity.Error);
        }
    }

    private static Color StatusColor(WebhookEventStatus status) => status switch
    {
        WebhookEventStatus.Processed => Color.Success,
        WebhookEventStatus.Failed => Color.Error,
        WebhookEventStatus.Dispatched => Color.Warning,
        WebhookEventStatus.Skipped => Color.Default,
        WebhookEventStatus.Received => Color.Info,
        _ => Color.Default,
    };

    public void Dispose()
    {
        _cts?.Cancel();
        _cts?.Dispose();
    }
}
