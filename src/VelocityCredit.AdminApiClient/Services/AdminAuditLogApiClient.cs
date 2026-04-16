using VelocityCredit.Contracts.Admin;
using VelocityCredit.Contracts.Common;
using Microsoft.Extensions.Logging;

namespace VelocityCredit.AdminApiClient.Services;

/// <summary>
/// API client for querying admin audit log entries.
/// </summary>
public sealed class AdminAuditLogApiClient : AdminApiClientServiceBase, IAdminAuditLogApiClient
{
    /// <summary>
    /// Initializes a new instance of the <see cref="AdminAuditLogApiClient"/> class.
    /// </summary>
    /// <param name="httpClient">The HTTP client instance.</param>
    /// <param name="logger">The logger instance.</param>
    public AdminAuditLogApiClient(HttpClient httpClient, ILogger<AdminAuditLogApiClient> logger)
        : base(httpClient, logger)
    {
    }

    /// <inheritdoc />
    protected override string BasePath => "api/v1/admin/audit-log";

    /// <inheritdoc />
    public Task<ApiResponse<PagedResult<AdminAuditLogDto>>> GetLogsAsync(
        int page = 1,
        int pageSize = 50,
        Guid? adminUserId = null,
        string? action = null,
        string? entityType = null,
        Guid? entityId = null,
        DateTime? from = null,
        DateTime? to = null,
        AuditSeverity? severity = null,
        CancellationToken cancellationToken = default)
    {
        var endpoint = $"?page={page}&pageSize={pageSize}";

        if (adminUserId.HasValue)
            endpoint += $"&adminUserId={adminUserId.Value}";

        if (!string.IsNullOrWhiteSpace(action))
            endpoint += $"&action={Uri.EscapeDataString(action)}";

        if (!string.IsNullOrWhiteSpace(entityType))
            endpoint += $"&entityType={Uri.EscapeDataString(entityType)}";

        if (entityId.HasValue)
            endpoint += $"&entityId={entityId.Value}";

        if (from.HasValue)
            endpoint += $"&from={from.Value:o}";

        if (to.HasValue)
            endpoint += $"&to={to.Value:o}";

        if (severity.HasValue)
            endpoint += $"&severity={severity.Value}";

        return GetAsync<PagedResult<AdminAuditLogDto>>(endpoint, cancellationToken);
    }
}
