using VelocityCredit.Contracts.Admin;
using VelocityCredit.Contracts.Common;

namespace VelocityCredit.AdminApiClient.Services;

/// <summary>
/// API client interface for querying admin audit log entries.
/// </summary>
public interface IAdminAuditLogApiClient
{
    /// <summary>
    /// Gets a paginated list of audit log entries with optional filters.
    /// </summary>
    /// <param name="page">Page number (1-based).</param>
    /// <param name="pageSize">Number of items per page.</param>
    /// <param name="adminUserId">Optional filter by admin user identifier.</param>
    /// <param name="action">Optional filter by action name (e.g., "ApplicationApproved").</param>
    /// <param name="entityType">Optional filter by entity type (e.g., "LoanApplication").</param>
    /// <param name="entityId">Optional filter by affected entity identifier.</param>
    /// <param name="from">Optional start date/time filter.</param>
    /// <param name="to">Optional end date/time filter.</param>
    /// <param name="severity">Optional severity level filter.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    Task<ApiResponse<PagedResult<AdminAuditLogDto>>> GetLogsAsync(
        int page = 1,
        int pageSize = 50,
        Guid? adminUserId = null,
        string? action = null,
        string? entityType = null,
        Guid? entityId = null,
        DateTime? from = null,
        DateTime? to = null,
        AuditSeverity? severity = null,
        CancellationToken cancellationToken = default);
}
