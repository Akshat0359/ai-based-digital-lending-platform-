using VelocityCredit.Contracts.Admin;
using VelocityCredit.Contracts.Common;
using VelocityCredit.Domain.Enums;

namespace VelocityCredit.AdminApiClient.Services;

/// <summary>
/// API client interface for admin reconciliation operations including report management,
/// item resolution, and settlement file uploads.
/// </summary>
public interface IAdminReconciliationApiClient
{
    /// <summary>
    /// Gets a paginated list of reconciliation reports with optional status and date filters.
    /// </summary>
    /// <param name="page">Page number (1-based).</param>
    /// <param name="pageSize">Number of items per page.</param>
    /// <param name="status">Optional status filter.</param>
    /// <param name="from">Optional start date filter.</param>
    /// <param name="to">Optional end date filter.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    Task<ApiResponse<PagedResult<ReconciliationReportSummaryDto>>> GetReportsAsync(
        int page = 1,
        int pageSize = 20,
        ReconciliationReportStatus? status = null,
        DateOnly? from = null,
        DateOnly? to = null,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Gets the detailed view of a reconciliation report including paginated line items.
    /// </summary>
    /// <param name="reportId">Identifier of the report.</param>
    /// <param name="itemPage">Page number for line items.</param>
    /// <param name="itemPageSize">Number of line items per page.</param>
    /// <param name="matchStatus">Optional match status filter for line items.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    Task<ApiResponse<ReconciliationReportDetailDto>> GetReportDetailAsync(
        Guid reportId,
        int itemPage = 1,
        int itemPageSize = 50,
        ReconciliationMatchStatus? matchStatus = null,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Triggers a new reconciliation run for the specified date range.
    /// </summary>
    /// <param name="request">The reconciliation run request.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    Task<ApiResponse<ReconciliationRunResultDto>> RunReconciliationAsync(
        RunReconciliationRequest request,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Resolves a reconciliation line item with the given resolution and notes.
    /// </summary>
    /// <param name="itemId">Identifier of the reconciliation item to resolve.</param>
    /// <param name="request">Resolution details.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    Task<ApiResponse<ResolveReconciliationItemResultDto>> ResolveItemAsync(
        Guid itemId,
        ResolveReconciliationItemRequest request,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Uploads a settlement file for reconciliation processing.
    /// </summary>
    /// <param name="fileStream">Stream containing the settlement file data.</param>
    /// <param name="fileName">Name of the settlement file.</param>
    /// <param name="settlementDate">Date the settlement corresponds to.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    Task<ApiResponse<SettlementUploadResultDto>> UploadSettlementAsync(
        Stream fileStream,
        string fileName,
        DateOnly settlementDate,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Exports a reconciliation report as a downloadable file.
    /// </summary>
    /// <param name="reportId">Identifier of the report to export.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>Raw byte content of the exported report.</returns>
    Task<byte[]> ExportReportAsync(
        Guid reportId,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Returns the canonical reconciliation lane catalogue. Phase 03 §20.2 (A16).
    /// </summary>
    Task<ApiResponse<List<VelocityCredit.Contracts.Payments.ReconciliationLaneDto>>> ListLanesAsync(
        CancellationToken cancellationToken = default);
}
