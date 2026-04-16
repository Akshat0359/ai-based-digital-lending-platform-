using VelocityCredit.Contracts.Admin;
using VelocityCredit.Contracts.Common;
using Microsoft.Extensions.Logging;

namespace VelocityCredit.AdminApiClient.Services;

/// <summary>
/// API client for admin user permission management operations.
/// </summary>
public sealed class AdminUserPermissionsApiClient : AdminApiClientServiceBase, IAdminUserPermissionsApiClient
{
    /// <summary>
    /// Initializes a new instance of the <see cref="AdminUserPermissionsApiClient"/> class.
    /// </summary>
    /// <param name="httpClient">The HTTP client instance.</param>
    /// <param name="logger">The logger instance.</param>
    public AdminUserPermissionsApiClient(HttpClient httpClient, ILogger<AdminUserPermissionsApiClient> logger)
        : base(httpClient, logger)
    {
    }

    /// <inheritdoc />
    protected override string BasePath => "api/v1/admin/users";

    /// <inheritdoc />
    public Task<ApiResponse<UserPermissionsDto>> GetDirectPermissionsAsync(
        Guid userId,
        CancellationToken cancellationToken = default)
        => GetAsync<UserPermissionsDto>(
            $"{userId}/permissions/direct",
            cancellationToken);

    /// <inheritdoc />
    public Task<ApiResponse<EffectiveUserPermissionsDto>> GetEffectivePermissionsAsync(
        Guid userId,
        CancellationToken cancellationToken = default)
        => GetAsync<EffectiveUserPermissionsDto>(
            $"{userId}/permissions/effective",
            cancellationToken);

    /// <inheritdoc />
    public Task<ApiResponse<UserPermissionsDto>> AssignPermissionsToUserAsync(
        Guid userId,
        ModifyUserPermissionsRequest request,
        CancellationToken cancellationToken = default)
        => PostAsync<ModifyUserPermissionsRequest, UserPermissionsDto>(
            $"{userId}/permissions",
            request,
            cancellationToken);

    /// <inheritdoc />
    public Task<ApiResponse<UserPermissionsDto>> RemovePermissionsFromUserAsync(
        Guid userId,
        ModifyUserPermissionsRequest request,
        CancellationToken cancellationToken = default)
        => DeleteWithBodyAsync<ModifyUserPermissionsRequest, UserPermissionsDto>(
            $"{userId}/permissions",
            request,
            cancellationToken);
}
