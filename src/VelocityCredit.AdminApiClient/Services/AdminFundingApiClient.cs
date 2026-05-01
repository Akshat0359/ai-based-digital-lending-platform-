using Microsoft.Extensions.Logging;
using VelocityCredit.Contracts.Common;
using VelocityCredit.Contracts.Payments;
using VelocityCredit.Domain.Enums;

namespace VelocityCredit.AdminApiClient.Services;

/// <summary>Admin API client for the merchant funding ledger (Phase 03 §20.2 A12–A14).</summary>
public interface IAdminFundingApiClient
{
    Task<ApiResponse<PagedResult<FundingLedgerEntryDto>>> ListAsync(
        FundingDirection? direction = null,
        DateTime? occurredFrom = null,
        DateTime? occurredTo = null,
        int pageNumber = 1,
        int pageSize = 25,
        CancellationToken cancellationToken = default);

    Task<ApiResponse<FundingLedgerEntryDto>> RecordTopUpAsync(
        RecordFundingTopUpRequest request,
        CancellationToken cancellationToken = default);

    Task<ApiResponse<FundingBalanceSnapshotDto>> GetBalanceAsync(
        CancellationToken cancellationToken = default);
}

/// <summary>Implementation of <see cref="IAdminFundingApiClient"/>.</summary>
public sealed class AdminFundingApiClient : AdminApiClientServiceBase, IAdminFundingApiClient
{
    public AdminFundingApiClient(HttpClient httpClient, ILogger<AdminFundingApiClient> logger)
        : base(httpClient, logger) { }

    protected override string BasePath => "api/v1/admin/funding-ledger";

    public Task<ApiResponse<PagedResult<FundingLedgerEntryDto>>> ListAsync(
        FundingDirection? direction = null,
        DateTime? occurredFrom = null,
        DateTime? occurredTo = null,
        int pageNumber = 1,
        int pageSize = 25,
        CancellationToken cancellationToken = default)
    {
        var endpoint = $"?pageNumber={pageNumber}&pageSize={pageSize}";
        if (direction.HasValue) endpoint += $"&direction={direction.Value}";
        if (occurredFrom.HasValue)
            endpoint += $"&occurredFrom={Uri.EscapeDataString(occurredFrom.Value.ToString("o"))}";
        if (occurredTo.HasValue)
            endpoint += $"&occurredTo={Uri.EscapeDataString(occurredTo.Value.ToString("o"))}";
        return GetAsync<PagedResult<FundingLedgerEntryDto>>(endpoint, cancellationToken);
    }

    public Task<ApiResponse<FundingLedgerEntryDto>> RecordTopUpAsync(
        RecordFundingTopUpRequest request, CancellationToken cancellationToken = default)
        => PostAsync<RecordFundingTopUpRequest, FundingLedgerEntryDto>(
            "top-up", request, cancellationToken);

    public Task<ApiResponse<FundingBalanceSnapshotDto>> GetBalanceAsync(
        CancellationToken cancellationToken = default)
        => GetAsync<FundingBalanceSnapshotDto>("balance", cancellationToken);
}

/// <summary>Admin API client for read-only Razorpay diagnostics (Phase 03 §23.6).</summary>
public interface IAdminRazorpayApiClient
{
    Task<ApiResponse<RazorpaySettingsDto>> GetSettingsAsync(CancellationToken cancellationToken = default);
}

/// <summary>Implementation of <see cref="IAdminRazorpayApiClient"/>.</summary>
public sealed class AdminRazorpayApiClient : AdminApiClientServiceBase, IAdminRazorpayApiClient
{
    public AdminRazorpayApiClient(HttpClient httpClient, ILogger<AdminRazorpayApiClient> logger)
        : base(httpClient, logger) { }

    protected override string BasePath => "api/v1/admin/razorpay";

    public Task<ApiResponse<RazorpaySettingsDto>> GetSettingsAsync(
        CancellationToken cancellationToken = default)
        => GetAsync<RazorpaySettingsDto>("settings", cancellationToken);
}
