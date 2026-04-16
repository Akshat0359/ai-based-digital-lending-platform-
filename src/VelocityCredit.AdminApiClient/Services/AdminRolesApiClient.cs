using VelocityCredit.Contracts.Admin;
using VelocityCredit.Contracts.Common;
using Microsoft.Extensions.Logging;

namespace VelocityCredit.AdminApiClient.Services;

/// <summary>
/// API client for admin role management operations.
/// </summary>
public sealed class AdminRolesApiClient : AdminApiClientServiceBase, IAdminRolesApiClient
{
    /// <summary>
    /// Initializes a new instance of the <see cref="AdminRolesApiClient"/> class.
    /// </summary>
    /// <param name="httpClient">The HTTP client instance.</param>
    /// <param name="logger">The logger instance.</param>
    public AdminRolesApiClient(HttpClient httpClient, ILogger<AdminRolesApiClient> logger)
        : base(httpClient, logger)
    {
    }

    /// <inheritdoc />
    protected override string BasePath => "api/v1/admin/roles";

    /// <inheritdoc />
    public Task<ApiResponse<IEnumerable<RoleDto>>> GetRolesAsync(
        CancellationToken cancellationToken = default)
        => GetAsync<IEnumerable<RoleDto>>(
            "",
            cancellationToken);

    /// <inheritdoc />
    public Task<ApiResponse<RoleDto>> CreateRoleAsync(
        CreateRoleRequest request,
        CancellationToken cancellationToken = default)
        => PostAsync<CreateRoleRequest, RoleDto>(
            "",
            request,
            cancellationToken);
}
