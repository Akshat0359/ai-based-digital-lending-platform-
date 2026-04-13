using VelocityCredit.Contracts.Common;
using VelocityCredit.Contracts.Notifications;
using Microsoft.Extensions.Logging;

namespace VelocityCredit.ApiClient.Services;

/// <summary>
/// API client for in-app notification operations.
/// </summary>
public sealed class NotificationsApiClient : ApiClientServiceBase, INotificationsApiClient
{
    /// <summary>
    /// Initializes a new instance of the <see cref="NotificationsApiClient"/> class.
    /// </summary>
    public NotificationsApiClient(HttpClient httpClient, ILogger<NotificationsApiClient> logger)
        : base(httpClient, logger)
    {
    }

    /// <inheritdoc/>
    protected override string BasePath => "api/v1/notifications";

    /// <inheritdoc/>
    public Task<ApiResponse<PagedResult<NotificationDto>>> GetNotificationsAsync(
        int pageNumber = 1,
        int pageSize = 20,
        CancellationToken ct = default)
        => GetAsync<PagedResult<NotificationDto>>(
            $"?pageNumber={pageNumber}&pageSize={pageSize}",
            ct);

    /// <inheritdoc/>
    public Task<ApiResponse<UnreadCountDto>> GetUnreadCountAsync(
        CancellationToken ct = default)
        => GetAsync<UnreadCountDto>("unread-count", ct);
}
