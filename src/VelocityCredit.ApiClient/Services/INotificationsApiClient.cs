using VelocityCredit.Contracts.Common;
using VelocityCredit.Contracts.Notifications;

namespace VelocityCredit.ApiClient.Services;

/// <summary>
/// API client interface for in-app notification operations.
/// </summary>
public interface INotificationsApiClient
{
    /// <summary>
    /// Gets a paginated list of the current user's in-app notifications.
    /// </summary>
    Task<ApiResponse<PagedResult<NotificationDto>>> GetNotificationsAsync(
        int pageNumber = 1,
        int pageSize = 20,
        CancellationToken ct = default);

    /// <summary>
    /// Gets the count of unread in-app notifications for the current user.
    /// </summary>
    Task<ApiResponse<UnreadCountDto>> GetUnreadCountAsync(
        CancellationToken ct = default);
}
