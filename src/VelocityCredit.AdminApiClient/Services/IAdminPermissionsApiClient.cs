using VelocityCredit.Contracts.Admin;
using VelocityCredit.Contracts.Common;

namespace VelocityCredit.AdminApiClient.Services;

/// <summary>
/// API client interface for admin permission management operations.
/// </summary>
public interface IAdminPermissionsApiClient
{
    /// <summary>
    /// Gets all available permissions.
    /// </summary>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>A list of all permissions.</returns>
    Task<ApiResponse<IEnumerable<PermissionDto>>> GetPermissionsAsync(
        CancellationToken cancellationToken = default);
}
