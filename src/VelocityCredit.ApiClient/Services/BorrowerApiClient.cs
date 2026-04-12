using VelocityCredit.Contracts.Common;
using VelocityCredit.Contracts.Lending;
using Microsoft.Extensions.Logging;

namespace VelocityCredit.ApiClient.Services;

/// <summary>
/// API client for borrower profile and KYC operations.
/// </summary>
public sealed class BorrowerApiClient : ApiClientServiceBase, IBorrowerApiClient
{
    /// <summary>
    /// Initializes a new instance of the <see cref="BorrowerApiClient"/> class.
    /// </summary>
    public BorrowerApiClient(HttpClient httpClient, ILogger<BorrowerApiClient> logger)
        : base(httpClient, logger)
    {
    }

    /// <inheritdoc/>
    protected override string BasePath => "api/v1/borrower";

    /// <inheritdoc/>
    public Task<ApiResponse<BorrowerProfileDto>> GetProfileAsync(
        CancellationToken cancellationToken = default)
        => GetAsync<BorrowerProfileDto>("profile", cancellationToken);

    /// <inheritdoc/>
    public Task<ApiResponse<BorrowerProfileDto>> CreateProfileAsync(
        CreateBorrowerProfileRequest request,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        return PostAsync<CreateBorrowerProfileRequest, BorrowerProfileDto>("profile", request, cancellationToken);
    }

    /// <inheritdoc/>
    public Task<ApiResponse<BorrowerProfileDto>> UpdateProfileAsync(
        UpdateBorrowerProfileRequest request,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        return PutAsync<UpdateBorrowerProfileRequest, BorrowerProfileDto>("profile", request, cancellationToken);
    }

    /// <inheritdoc/>
    public Task<ApiResponse<BorrowerProfileDto>> SubmitKycAsync(
        CancellationToken cancellationToken = default)
        => PostAsync<object, BorrowerProfileDto>("kyc/submit", new { }, cancellationToken);
}
