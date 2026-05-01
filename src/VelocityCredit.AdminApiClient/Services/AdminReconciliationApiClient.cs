using System.Net.Http.Headers;
using VelocityCredit.Contracts.Admin;
using VelocityCredit.Contracts.Common;
using VelocityCredit.Domain.Enums;
using Microsoft.Extensions.Logging;

namespace VelocityCredit.AdminApiClient.Services;

/// <summary>
/// API client for admin reconciliation operations including report management,
/// item resolution, and settlement file uploads.
/// </summary>
public sealed class AdminReconciliationApiClient : AdminApiClientServiceBase, IAdminReconciliationApiClient
{
    /// <summary>
    /// Initializes a new instance of the <see cref="AdminReconciliationApiClient"/> class.
    /// </summary>
    /// <param name="httpClient">The HTTP client instance.</param>
    /// <param name="logger">The logger instance.</param>
    public AdminReconciliationApiClient(HttpClient httpClient, ILogger<AdminReconciliationApiClient> logger)
        : base(httpClient, logger)
    {
    }

    /// <inheritdoc />
    protected override string BasePath => "api/v1/admin/reconciliation";

    /// <inheritdoc />
    public Task<ApiResponse<PagedResult<ReconciliationReportSummaryDto>>> GetReportsAsync(
        int page = 1,
        int pageSize = 20,
        ReconciliationReportStatus? status = null,
        DateOnly? from = null,
        DateOnly? to = null,
        CancellationToken cancellationToken = default)
    {
        var endpoint = $"reports?page={page}&pageSize={pageSize}";

        if (status.HasValue)
            endpoint += $"&status={status.Value}";

        if (from.HasValue)
            endpoint += $"&from={from.Value:yyyy-MM-dd}";

        if (to.HasValue)
            endpoint += $"&to={to.Value:yyyy-MM-dd}";

        return GetAsync<PagedResult<ReconciliationReportSummaryDto>>(endpoint, cancellationToken);
    }

    /// <inheritdoc />
    public Task<ApiResponse<ReconciliationReportDetailDto>> GetReportDetailAsync(
        Guid reportId,
        int itemPage = 1,
        int itemPageSize = 50,
        ReconciliationMatchStatus? matchStatus = null,
        CancellationToken cancellationToken = default)
    {
        var endpoint = $"reports/{reportId}?itemPage={itemPage}&itemPageSize={itemPageSize}";

        if (matchStatus.HasValue)
            endpoint += $"&matchStatus={matchStatus.Value}";

        return GetAsync<ReconciliationReportDetailDto>(endpoint, cancellationToken);
    }

    /// <inheritdoc />
    public Task<ApiResponse<ReconciliationRunResultDto>> RunReconciliationAsync(
        RunReconciliationRequest request,
        CancellationToken cancellationToken = default)
        => PostAsync<RunReconciliationRequest, ReconciliationRunResultDto>(
            "reports/run", request, cancellationToken);

    /// <inheritdoc />
    public Task<ApiResponse<ResolveReconciliationItemResultDto>> ResolveItemAsync(
        Guid itemId,
        ResolveReconciliationItemRequest request,
        CancellationToken cancellationToken = default)
        => PutAsync<ResolveReconciliationItemRequest, ResolveReconciliationItemResultDto>(
            $"items/{itemId}/resolve", request, cancellationToken);

    /// <inheritdoc />
    public async Task<ApiResponse<SettlementUploadResultDto>> UploadSettlementAsync(
        Stream fileStream,
        string fileName,
        DateOnly settlementDate,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(fileStream);
        ArgumentException.ThrowIfNullOrWhiteSpace(fileName);

        using var content = new MultipartFormDataContent();

        var streamContent = new StreamContent(fileStream);
        streamContent.Headers.ContentType =
            new MediaTypeHeaderValue("application/octet-stream");
        content.Add(streamContent, "file", fileName);
        content.Add(new StringContent(settlementDate.ToString("yyyy-MM-dd")), "settlementDate");

        return await PostMultipartAsync<SettlementUploadResultDto>(
            "reports/upload-settlement", content, cancellationToken);
    }

    /// <inheritdoc />
    public Task<byte[]> ExportReportAsync(
        Guid reportId,
        CancellationToken cancellationToken = default)
        => GetBytesAsync($"reports/{reportId}/export", cancellationToken);

    /// <inheritdoc />
    public Task<ApiResponse<List<VelocityCredit.Contracts.Payments.ReconciliationLaneDto>>> ListLanesAsync(
        CancellationToken cancellationToken = default)
        => GetAsync<List<VelocityCredit.Contracts.Payments.ReconciliationLaneDto>>("lanes", cancellationToken);
}
