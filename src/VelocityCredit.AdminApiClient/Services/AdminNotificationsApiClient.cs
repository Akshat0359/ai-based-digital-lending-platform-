using VelocityCredit.Contracts.Common;
using VelocityCredit.Contracts.Notifications;
using Microsoft.Extensions.Logging;

namespace VelocityCredit.AdminApiClient.Services;

/// <summary>
/// API client for admin notification management operations.
/// </summary>
public sealed class AdminNotificationsApiClient : AdminApiClientServiceBase, IAdminNotificationsApiClient
{
    /// <summary>
    /// Initializes a new instance of the <see cref="AdminNotificationsApiClient"/> class.
    /// </summary>
    /// <param name="httpClient">The HTTP client instance.</param>
    /// <param name="logger">The logger instance.</param>
    public AdminNotificationsApiClient(HttpClient httpClient, ILogger<AdminNotificationsApiClient> logger)
        : base(httpClient, logger)
    {
    }

    /// <inheritdoc />
    protected override string BasePath => "api/v1/admin/notifications";

    /// <inheritdoc />
    public Task<ApiResponse<PagedResult<NotificationDto>>> ListNotificationsAsync(
        int pageNumber = 1,
        int pageSize = 20,
        CancellationToken cancellationToken = default)
        => GetAsync<PagedResult<NotificationDto>>(
            $"?pageNumber={pageNumber}&pageSize={pageSize}",
            cancellationToken);

    /// <inheritdoc />
    public Task<ApiResponse<UnreadCountDto>> GetStatsAsync(
        CancellationToken cancellationToken = default)
        => GetAsync<UnreadCountDto>(
            "stats",
            cancellationToken);

    /// <inheritdoc />
    public Task<ApiResponse<bool>> RetryNotificationAsync(
        Guid id,
        CancellationToken cancellationToken = default)
        => PostAsync<object, bool>(
            $"{id}/retry",
            new { },
            cancellationToken);
}
