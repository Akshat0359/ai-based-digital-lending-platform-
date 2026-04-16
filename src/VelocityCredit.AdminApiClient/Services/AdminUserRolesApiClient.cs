using VelocityCredit.Contracts.Admin;
using VelocityCredit.Contracts.Common;
using Microsoft.Extensions.Logging;

namespace VelocityCredit.AdminApiClient.Services;

/// <summary>
/// API client for admin user role assignment operations.
/// </summary>
public sealed class AdminUserRolesApiClient : AdminApiClientServiceBase, IAdminUserRolesApiClient
{
    /// <summary>
    /// Initializes a new instance of the <see cref="AdminUserRolesApiClient"/> class.
    /// </summary>
    /// <param name="httpClient">The HTTP client instance.</param>
    /// <param name="logger">The logger instance.</param>
    public AdminUserRolesApiClient(HttpClient httpClient, ILogger<AdminUserRolesApiClient> logger)
        : base(httpClient, logger)
    {
    }

    /// <inheritdoc />
    protected override string BasePath => "api/v1/admin/userroles";

    /// <inheritdoc />
    public Task<ApiResponse<IEnumerable<RoleDto>>> GetUserRolesAsync(
        Guid userId,
        CancellationToken cancellationToken = default)
        => GetAsync<IEnumerable<RoleDto>>(
            $"{userId}",
            cancellationToken);

    /// <inheritdoc />
    public Task<ApiResponse<object>> AssignRoleAsync(
        AssignRoleRequest request,
        CancellationToken cancellationToken = default)
        => PostAsync<AssignRoleRequest, object>(
            "assign",
            request,
            cancellationToken);

    /// <inheritdoc />
    public Task<ApiResponse<bool>> RemoveRoleAsync(
        Guid userId,
        Guid roleId,
        CancellationToken cancellationToken = default)
        => DeleteAsync(
            $"{userId}/roles/{roleId}",
            cancellationToken);
}
