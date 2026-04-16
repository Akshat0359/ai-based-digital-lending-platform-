using VelocityCredit.Contracts.Admin;
using VelocityCredit.Contracts.Common;
using Microsoft.Extensions.Logging;

namespace VelocityCredit.AdminApiClient.Services;

/// <summary>
/// API client for admin permission management operations.
/// </summary>
public sealed class AdminPermissionsApiClient : AdminApiClientServiceBase, IAdminPermissionsApiClient
{
    /// <summary>
    /// Initializes a new instance of the <see cref="AdminPermissionsApiClient"/> class.
    /// </summary>
    /// <param name="httpClient">The HTTP client instance.</param>
    /// <param name="logger">The logger instance.</param>
    public AdminPermissionsApiClient(HttpClient httpClient, ILogger<AdminPermissionsApiClient> logger)
        : base(httpClient, logger)
    {
    }

    /// <inheritdoc />
    protected override string BasePath => "api/v1/admin/permissions";

    /// <inheritdoc />
    public Task<ApiResponse<IEnumerable<PermissionDto>>> GetPermissionsAsync(
        CancellationToken cancellationToken = default)
        => GetAsync<IEnumerable<PermissionDto>>(
            "",
            cancellationToken);
}
