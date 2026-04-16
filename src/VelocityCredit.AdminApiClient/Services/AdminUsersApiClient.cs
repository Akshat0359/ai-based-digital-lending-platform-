using VelocityCredit.Contracts.Admin;
using VelocityCredit.Contracts.Common;
using Microsoft.Extensions.Logging;

namespace VelocityCredit.AdminApiClient.Services;

/// <summary>
/// API client for admin user management operations.
/// </summary>
public sealed class AdminUsersApiClient : AdminApiClientServiceBase, IAdminUsersApiClient
{
    /// <summary>
    /// Initializes a new instance of the <see cref="AdminUsersApiClient"/> class.
    /// </summary>
    /// <param name="httpClient">The HTTP client instance.</param>
    /// <param name="logger">The logger instance.</param>
    public AdminUsersApiClient(HttpClient httpClient, ILogger<AdminUsersApiClient> logger)
        : base(httpClient, logger)
    {
    }

    /// <inheritdoc />
    protected override string BasePath => "api/v1/admin/users";

    /// <inheritdoc />
    public Task<ApiResponse<IEnumerable<UserDto>>> GetUsersAsync(
        int pageNumber = 1,
        int pageSize = 20,
        CancellationToken cancellationToken = default)
        => GetAsync<IEnumerable<UserDto>>(
            $"?pageNumber={pageNumber}&pageSize={pageSize}",
            cancellationToken);

    /// <inheritdoc />
    public Task<ApiResponse<UserDto>> CreateUserAsync(
        CreateUserRequest request,
        CancellationToken cancellationToken = default)
        => PostAsync<CreateUserRequest, UserDto>(
            "",
            request,
            cancellationToken);

    /// <inheritdoc />
    public Task<ApiResponse<bool>> DeleteUserAsync(
        Guid id,
        CancellationToken cancellationToken = default)
        => DeleteAsync(
            $"{id}",
            cancellationToken);
}
