using VelocityCredit.Contracts.Admin;
using VelocityCredit.Contracts.Common;
using Microsoft.Extensions.Logging;

namespace VelocityCredit.AdminApiClient.Services;

/// <summary>
/// API client for admin role permission management operations.
/// </summary>
public sealed class AdminRolePermissionsApiClient : AdminApiClientServiceBase, IAdminRolePermissionsApiClient
{
    /// <summary>
    /// Initializes a new instance of the <see cref="AdminRolePermissionsApiClient"/> class.
    /// </summary>
    /// <param name="httpClient">The HTTP client instance.</param>
    /// <param name="logger">The logger instance.</param>
    public AdminRolePermissionsApiClient(HttpClient httpClient, ILogger<AdminRolePermissionsApiClient> logger)
        : base(httpClient, logger)
    {
    }

    /// <inheritdoc />
    protected override string BasePath => "api/v1/admin/roles";

    /// <inheritdoc />
    public Task<ApiResponse<RolePermissionsDto>> GetRolePermissionsAsync(
        Guid roleId,
        CancellationToken cancellationToken = default)
        => GetAsync<RolePermissionsDto>(
            $"{roleId}/permissions",
            cancellationToken);

    /// <inheritdoc />
    public Task<ApiResponse<RolePermissionsDto>> AssignPermissionsToRoleAsync(
        Guid roleId,
        ModifyRolePermissionsRequest request,
        CancellationToken cancellationToken = default)
        => PostAsync<ModifyRolePermissionsRequest, RolePermissionsDto>(
            $"{roleId}/permissions",
            request,
            cancellationToken);

    /// <inheritdoc />
    public Task<ApiResponse<RolePermissionsDto>> RemovePermissionsFromRoleAsync(
        Guid roleId,
        ModifyRolePermissionsRequest request,
        CancellationToken cancellationToken = default)
        => DeleteWithBodyAsync<ModifyRolePermissionsRequest, RolePermissionsDto>(
            $"{roleId}/permissions",
            request,
            cancellationToken);
}
