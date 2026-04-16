using VelocityCredit.Contracts.Admin;
using VelocityCredit.Contracts.Common;

namespace VelocityCredit.AdminApiClient.Services;

/// <summary>
/// API client interface for admin user permission management operations.
/// </summary>
public interface IAdminUserPermissionsApiClient
{
    /// <summary>
    /// Gets the direct permissions assigned to a specific user.
    /// </summary>
    /// <param name="userId">The unique identifier of the user.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>The user with their directly assigned permissions.</returns>
    Task<ApiResponse<UserPermissionsDto>> GetDirectPermissionsAsync(
        Guid userId,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Gets the effective permissions for a specific user, including permissions inherited from roles.
    /// </summary>
    /// <param name="userId">The unique identifier of the user.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>The user with their effective permissions.</returns>
    Task<ApiResponse<EffectiveUserPermissionsDto>> GetEffectivePermissionsAsync(
        Guid userId,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Assigns permissions directly to a user.
    /// </summary>
    /// <param name="userId">The unique identifier of the user.</param>
    /// <param name="request">The request containing the permission names to assign.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>The updated user with their directly assigned permissions.</returns>
    Task<ApiResponse<UserPermissionsDto>> AssignPermissionsToUserAsync(
        Guid userId,
        ModifyUserPermissionsRequest request,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Removes permissions from a user.
    /// </summary>
    /// <param name="userId">The unique identifier of the user.</param>
    /// <param name="request">The request containing the permission names to remove.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>The updated user with their remaining permissions.</returns>
    Task<ApiResponse<UserPermissionsDto>> RemovePermissionsFromUserAsync(
        Guid userId,
        ModifyUserPermissionsRequest request,
        CancellationToken cancellationToken = default);
}
