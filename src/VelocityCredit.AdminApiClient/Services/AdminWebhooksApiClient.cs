using Microsoft.Extensions.Logging;
using VelocityCredit.Contracts.Common;
using VelocityCredit.Contracts.Payments;
using VelocityCredit.Domain.Enums;

namespace VelocityCredit.AdminApiClient.Services;

/// <summary>Admin API client for the Razorpay webhook inbox (Phase 03 §20.2 A1–A4).</summary>
public interface IAdminWebhooksApiClient
{
    Task<ApiResponse<PagedResult<WebhookEventSummaryDto>>> ListAsync(
        WebhookEventStatus? status = null,
        string? eventType = null,
        DateTime? receivedFrom = null,
        DateTime? receivedTo = null,
        int pageNumber = 1,
        int pageSize = 25,
        CancellationToken cancellationToken = default);

    Task<ApiResponse<WebhookEventDetailDto>> GetAsync(
        Guid id, CancellationToken cancellationToken = default);

    Task<ApiResponse<bool>> RetryAsync(Guid id, CancellationToken cancellationToken = default);

    Task<ApiResponse<bool>> ResolveAsync(
        Guid id, string note, CancellationToken cancellationToken = default);
}

/// <summary>Implementation of <see cref="IAdminWebhooksApiClient"/>.</summary>
public sealed class AdminWebhooksApiClient : AdminApiClientServiceBase, IAdminWebhooksApiClient
{
    public AdminWebhooksApiClient(HttpClient httpClient, ILogger<AdminWebhooksApiClient> logger)
        : base(httpClient, logger) { }

    protected override string BasePath => "api/v1/admin/webhooks";

    public Task<ApiResponse<PagedResult<WebhookEventSummaryDto>>> ListAsync(
        WebhookEventStatus? status = null,
        string? eventType = null,
        DateTime? receivedFrom = null,
        DateTime? receivedTo = null,
        int pageNumber = 1,
        int pageSize = 25,
        CancellationToken cancellationToken = default)
    {
        var endpoint = $"?pageNumber={pageNumber}&pageSize={pageSize}";
        if (status.HasValue) endpoint += $"&status={status.Value}";
        if (!string.IsNullOrWhiteSpace(eventType))
            endpoint += $"&eventType={Uri.EscapeDataString(eventType)}";
        if (receivedFrom.HasValue)
            endpoint += $"&receivedFrom={Uri.EscapeDataString(receivedFrom.Value.ToString("o"))}";
        if (receivedTo.HasValue)
            endpoint += $"&receivedTo={Uri.EscapeDataString(receivedTo.Value.ToString("o"))}";
        return GetAsync<PagedResult<WebhookEventSummaryDto>>(endpoint, cancellationToken);
    }

    public Task<ApiResponse<WebhookEventDetailDto>> GetAsync(
        Guid id, CancellationToken cancellationToken = default)
        => GetAsync<WebhookEventDetailDto>($"{id}", cancellationToken);

    public Task<ApiResponse<bool>> RetryAsync(Guid id, CancellationToken cancellationToken = default)
        => PostAsync<object, bool>($"{id}/retry", new { }, cancellationToken);

    public Task<ApiResponse<bool>> ResolveAsync(
        Guid id, string note, CancellationToken cancellationToken = default)
        => PostAsync<object, bool>($"{id}/resolve", new { Note = note }, cancellationToken);
}
