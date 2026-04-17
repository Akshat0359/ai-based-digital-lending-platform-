using Microsoft.AspNetCore.Components;
using MudBlazor;
using VelocityCredit.AdminApiClient.Exceptions;
using VelocityCredit.AdminApiClient.Services;
using VelocityCredit.AdminUi.Components;
using VelocityCredit.Contracts.Notifications;

namespace VelocityCredit.AdminUi.Pages;

/// <summary>
/// Admin notifications inbox — paged list of delivery records with an unread
/// counter and per-row retry for failed sends.
/// Route: /admin/notifications
/// </summary>
public partial class AdminNotifications : ComponentBase
{
    private MudTable<NotificationDto> table = null!;
    private bool isLoading;
    private string? errorMessage;
    private UnreadCountDto? unreadCount;
    private Guid? retryingId;

    /// <summary>Gets or sets the admin notifications API client.</summary>
    [Inject]
    public IAdminNotificationsApiClient AdminNotificationsApiClient { get; set; } = default!;

    /// <summary>Gets or sets the snackbar service for transient notifications.</summary>
    [Inject]
    public ISnackbar Snackbar { get; set; } = default!;

    /// <inheritdoc/>
    protected override async Task OnInitializedAsync()
    {
        await LoadStatsAsync();
    }

    private async Task LoadStatsAsync()
    {
        try
        {
            var response = await AdminNotificationsApiClient.GetStatsAsync();
            if (response is { Success: true, Data: not null })
            {
                unreadCount = response.Data;
            }
        }
        catch (Exception)
        {
            // Stats are best-effort; the table still works without them.
        }
    }

    /// <summary>
    /// Server-side data callback for <see cref="MudTable{T}"/>.
    /// </summary>
    private async Task<TableData<NotificationDto>> ServerReload(TableState state, CancellationToken ct)
    {
        isLoading = true;
        errorMessage = null;

        try
        {
            var pageNumber = state.Page + 1;
            var response = await AdminNotificationsApiClient.ListNotificationsAsync(
                pageNumber: pageNumber,
                pageSize: state.PageSize,
                cancellationToken: ct);

            if (response is { Success: true, Data: not null })
            {
                return new TableData<NotificationDto>
                {
                    Items = response.Data.Items,
                    TotalItems = response.Data.TotalCount
                };
            }

            errorMessage = response.Message ?? "Failed to load notifications.";
            return new TableData<NotificationDto>
            {
                Items = Array.Empty<NotificationDto>(),
                TotalItems = 0
            };
        }
        catch (OperationCanceledException)
        {
            return new TableData<NotificationDto>
            {
                Items = Array.Empty<NotificationDto>(),
                TotalItems = 0
            };
        }
        catch (Exception ex)
        {
            errorMessage = $"Error loading notifications: {ex.Message}";
            return new TableData<NotificationDto>
            {
                Items = Array.Empty<NotificationDto>(),
                TotalItems = 0
            };
        }
        finally
        {
            isLoading = false;
        }
    }

    private async Task ReloadAsync()
    {
        await LoadStatsAsync();
        await table.ReloadServerData();
    }

    private async Task RetryAsync(NotificationDto notification)
    {
        retryingId = notification.Id;
        try
        {
            var response = await AdminNotificationsApiClient.RetryNotificationAsync(notification.Id);
            if (response.Success)
            {
                Snackbar.Add("Notification retry queued.", Severity.Success);
                await table.ReloadServerData();
            }
            else
            {
                Snackbar.Add(
                    response.Message ?? "Retry is not yet implemented on the backend.",
                    Severity.Warning);
            }
        }
        catch (ValidationException ex)
        {
            // Backend currently returns 400 with a stub message; surface it as a warning.
            Snackbar.Add(ex.Message, Severity.Warning);
        }
        catch (Exception ex)
        {
            Snackbar.Add($"Retry failed: {ex.Message}", Severity.Error);
        }
        finally
        {
            retryingId = null;
        }
    }
}
