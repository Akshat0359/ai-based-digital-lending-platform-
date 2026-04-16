using VelocityCredit.Contracts.Admin;
using VelocityCredit.Contracts.Common;

namespace VelocityCredit.AdminApiClient.Services;

/// <summary>
/// API client interface for admin user management operations.
/// </summary>
public interface IAdminUsersApiClient
{
    /// <summary>
    /// Gets a paginated list of users.
    /// </summary>
    /// <param name="pageNumber">The page number to retrieve.</param>
    /// <param name="pageSize">The number of users per page.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>A paginated list of users.</returns>
    Task<ApiResponse<IEnumerable<UserDto>>> GetUsersAsync(
        int pageNumber = 1,
        int pageSize = 20,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Creates a new user.
    /// </summary>
    /// <param name="request">The create user request.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>The created user.</returns>
    Task<ApiResponse<UserDto>> CreateUserAsync(
        CreateUserRequest request,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Deletes a user by their identifier.
    /// </summary>
    /// <param name="id">The unique identifier of the user to delete.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>A value indicating whether the deletion was successful.</returns>
    Task<ApiResponse<bool>> DeleteUserAsync(
        Guid id,
        CancellationToken cancellationToken = default);
}
