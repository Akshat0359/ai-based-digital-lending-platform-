using VelocityCredit.Contracts.Admin;
using VelocityCredit.Contracts.Common;

namespace VelocityCredit.AdminApiClient.Services;

/// <summary>
/// API client interface for admin system initialization operations.
/// </summary>
public interface IAdminInitializationApiClient
{
    /// <summary>
    /// Initializes the system with the specified configuration.
    /// </summary>
    /// <param name="request">The initialization request details.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    Task<ApiResponse<InitializationResultDto>> InitializeAsync(
        InitializeSystemRequest request,
        CancellationToken cancellationToken = default);
}
