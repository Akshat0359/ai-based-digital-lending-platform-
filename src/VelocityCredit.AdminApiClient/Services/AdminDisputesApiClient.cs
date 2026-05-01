using Microsoft.Extensions.Logging;
using VelocityCredit.Contracts.Common;
using VelocityCredit.Contracts.Payments;
using VelocityCredit.Domain.Enums;

namespace VelocityCredit.AdminApiClient.Services;

/// <summary>Admin API client for the dispute (chargeback) workflow (Phase 03 §20.2 A8–A11).</summary>
public interface IAdminDisputesApiClient
{
    Task<ApiResponse<PagedResult<DisputeDto>>> ListAsync(
        DisputeStatus? status = null,
        DateTime? raisedFrom = null,
        DateTime? raisedTo = null,
        int pageNumber = 1,
        int pageSize = 25,
        CancellationToken cancellationToken = default);

    Task<ApiResponse<DisputeDto>> GetAsync(Guid id, CancellationToken cancellationToken = default);

    Task<ApiResponse<bool>> SubmitEvidenceAsync(
        Guid id,
        Guid evidenceDocumentId,
        string? summary = null,
        string? customerCommunication = null,
        string? note = null,
        CancellationToken cancellationToken = default);

    Task<ApiResponse<bool>> EscalateAsync(Guid id, string note, CancellationToken cancellationToken = default);
}

/// <summary>Implementation of <see cref="IAdminDisputesApiClient"/>.</summary>
public sealed class AdminDisputesApiClient : AdminApiClientServiceBase, IAdminDisputesApiClient
{
    public AdminDisputesApiClient(HttpClient httpClient, ILogger<AdminDisputesApiClient> logger)
        : base(httpClient, logger) { }

    protected override string BasePath => "api/v1/admin/disputes";

    public Task<ApiResponse<PagedResult<DisputeDto>>> ListAsync(
        DisputeStatus? status = null,
        DateTime? raisedFrom = null,
        DateTime? raisedTo = null,
        int pageNumber = 1,
        int pageSize = 25,
        CancellationToken cancellationToken = default)
    {
        var endpoint = $"?pageNumber={pageNumber}&pageSize={pageSize}";
        if (status.HasValue) endpoint += $"&status={status.Value}";
        if (raisedFrom.HasValue)
            endpoint += $"&raisedFrom={Uri.EscapeDataString(raisedFrom.Value.ToString("o"))}";
        if (raisedTo.HasValue)
            endpoint += $"&raisedTo={Uri.EscapeDataString(raisedTo.Value.ToString("o"))}";
        return GetAsync<PagedResult<DisputeDto>>(endpoint, cancellationToken);
    }

    public Task<ApiResponse<DisputeDto>> GetAsync(Guid id, CancellationToken cancellationToken = default)
        => GetAsync<DisputeDto>($"{id}", cancellationToken);

    public Task<ApiResponse<bool>> SubmitEvidenceAsync(
        Guid id,
        Guid evidenceDocumentId,
        string? summary = null,
        string? customerCommunication = null,
        string? note = null,
        CancellationToken cancellationToken = default)
        => PostAsync<object, bool>(
            $"{id}/evidence",
            new
            {
                EvidenceDocumentId = evidenceDocumentId,
                Summary = summary,
                CustomerCommunication = customerCommunication,
                Note = note,
            },
            cancellationToken);

    public Task<ApiResponse<bool>> EscalateAsync(Guid id, string note, CancellationToken cancellationToken = default)
        => PostAsync<object, bool>($"{id}/escalate", new { Note = note }, cancellationToken);
}
