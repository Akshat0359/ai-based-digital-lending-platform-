using VelocityCredit.Contracts.Admin;
using VelocityCredit.Contracts.Common;

namespace VelocityCredit.AdminApiClient.Services;

/// <summary>
/// API client interface for admin role permission management operations.
/// </summary>
public interface IAdminRolePermissionsApiClient
{
    /// <summary>
    /// Gets the permissions assigned to a specific role.
    /// </summary>
    /// <param name="roleId">The unique identifier of the role.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>The role with its assigned permissions.</returns>
    Task<ApiResponse<RolePermissionsDto>> GetRolePermissionsAsync(
        Guid roleId,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Assigns permissions to a role.
    /// </summary>
    /// <param name="roleId">The unique identifier of the role.</param>
    /// <param name="request">The request containing the permission names to assign.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>The updated role with its assigned permissions.</returns>
    Task<ApiResponse<RolePermissionsDto>> AssignPermissionsToRoleAsync(
        Guid roleId,
        ModifyRolePermissionsRequest request,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Removes permissions from a role.
    /// </summary>
    /// <param name="roleId">The unique identifier of the role.</param>
    /// <param name="request">The request containing the permission names to remove.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>The updated role with its remaining permissions.</returns>
    Task<ApiResponse<RolePermissionsDto>> RemovePermissionsFromRoleAsync(
        Guid roleId,
        ModifyRolePermissionsRequest request,
        CancellationToken cancellationToken = default);
}
