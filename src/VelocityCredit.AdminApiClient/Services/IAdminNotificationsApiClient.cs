using VelocityCredit.Contracts.Common;
using VelocityCredit.Contracts.Notifications;

namespace VelocityCredit.AdminApiClient.Services;

/// <summary>
/// API client interface for admin notification management operations.
/// </summary>
public interface IAdminNotificationsApiClient
{
    /// <summary>
    /// Gets a paginated list of notifications.
    /// </summary>
    /// <param name="pageNumber">The page number to retrieve.</param>
    /// <param name="pageSize">The number of notifications per page.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>A paginated list of notifications.</returns>
    Task<ApiResponse<PagedResult<NotificationDto>>> ListNotificationsAsync(
        int pageNumber = 1,
        int pageSize = 20,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Gets notification statistics including unread count.
    /// </summary>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>The unread notification count.</returns>
    Task<ApiResponse<UnreadCountDto>> GetStatsAsync(
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Retries sending a failed notification.
    /// </summary>
    /// <param name="id">The unique identifier of the notification.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>A value indicating whether the retry was successful.</returns>
    Task<ApiResponse<bool>> RetryNotificationAsync(
        Guid id,
        CancellationToken cancellationToken = default);
}
