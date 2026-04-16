using VelocityCredit.Contracts.Admin;
using VelocityCredit.Contracts.Common;
using Microsoft.Extensions.Logging;

namespace VelocityCredit.AdminApiClient.Services;

/// <summary>
/// API client for admin system initialization operations.
/// </summary>
public sealed class AdminInitializationApiClient : AdminApiClientServiceBase, IAdminInitializationApiClient
{
    /// <summary>
    /// Initializes a new instance of the <see cref="AdminInitializationApiClient"/> class.
    /// </summary>
    /// <param name="httpClient">The HTTP client instance.</param>
    /// <param name="logger">The logger instance.</param>
    public AdminInitializationApiClient(HttpClient httpClient, ILogger<AdminInitializationApiClient> logger)
        : base(httpClient, logger)
    {
    }

    /// <inheritdoc />
    protected override string BasePath => "api/v1/admin/initialization";

    /// <inheritdoc />
    public Task<ApiResponse<InitializationResultDto>> InitializeAsync(
        InitializeSystemRequest request,
        CancellationToken cancellationToken = default)
        => PostAsync<InitializeSystemRequest, InitializationResultDto>(
            "initialize",
            request,
            cancellationToken);
}
