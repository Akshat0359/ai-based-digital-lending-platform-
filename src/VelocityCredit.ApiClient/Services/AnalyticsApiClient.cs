using System.Net.Http.Headers;
using VelocityCredit.Contracts.Analytics;
using VelocityCredit.Contracts.Common;
using Microsoft.Extensions.Logging;

namespace VelocityCredit.ApiClient.Services;

/// <summary>
/// API client for bank statement analytics operations including
/// upload, transaction browsing, and financial analysis retrieval.
/// </summary>
public sealed class AnalyticsApiClient : ApiClientServiceBase, IAnalyticsApiClient
{
    /// <summary>
    /// Initializes a new instance of the <see cref="AnalyticsApiClient"/> class.
    /// </summary>
    public AnalyticsApiClient(HttpClient httpClient, ILogger<AnalyticsApiClient> logger)
        : base(httpClient, logger)
    {
    }

    /// <inheritdoc/>
    protected override string BasePath => "api/v1/analytics";

    /// <inheritdoc/>
    public Task<ApiResponse<TransactionLogSummaryDto>> UploadStatementAsync(
        Stream fileStream,
        string fileName,
        string? bankName,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(fileStream);
        ArgumentException.ThrowIfNullOrWhiteSpace(fileName);

        var content = new MultipartFormDataContent();
        var streamContent = new StreamContent(fileStream);
        streamContent.Headers.ContentType = new MediaTypeHeaderValue("application/octet-stream");
        content.Add(streamContent, "file", fileName);

        if (!string.IsNullOrWhiteSpace(bankName))
        {
            content.Add(new StringContent(bankName), "bankName");
        }

        return PostMultipartAsync<TransactionLogSummaryDto>("upload", content, ct);
    }

    /// <inheritdoc/>
    public Task<ApiResponse<PagedResult<TransactionLogSummaryDto>>> GetTransactionLogsAsync(
        int pageNumber = 1,
        int pageSize = 20,
        CancellationToken ct = default)
        => GetAsync<PagedResult<TransactionLogSummaryDto>>(
            $"logs?pageNumber={pageNumber}&pageSize={pageSize}",
            ct);

    /// <inheritdoc/>
    public Task<ApiResponse<PagedResult<TransactionRecordDto>>> GetTransactionsAsync(
        Guid logId,
        string? category = null,
        string? type = null,
        int pageNumber = 1,
        int pageSize = 50,
        CancellationToken ct = default)
    {
        var query = $"logs/{logId}/transactions?pageNumber={pageNumber}&pageSize={pageSize}";
        if (!string.IsNullOrWhiteSpace(category))
        {
            query += $"&category={Uri.EscapeDataString(category)}";
        }

        if (!string.IsNullOrWhiteSpace(type))
        {
            query += $"&type={Uri.EscapeDataString(type)}";
        }

        return GetAsync<PagedResult<TransactionRecordDto>>(query, ct);
    }

    /// <inheritdoc/>
    public Task<ApiResponse<FinancialStatementDto>> GetFinancialStatementAsync(
        Guid logId,
        CancellationToken ct = default)
        => GetAsync<FinancialStatementDto>($"logs/{logId}/statement", ct);

    /// <inheritdoc/>
    public Task<ApiResponse<IncomeAnalysisDto>> GetIncomeAnalysisAsync(
        Guid logId,
        CancellationToken ct = default)
        => GetAsync<IncomeAnalysisDto>($"logs/{logId}/income", ct);

    /// <inheritdoc/>
    public Task<ApiResponse<ExpenseAnalysisDto>> GetExpenseAnalysisAsync(
        Guid logId,
        CancellationToken ct = default)
        => GetAsync<ExpenseAnalysisDto>($"logs/{logId}/expenses", ct);

    /// <inheritdoc/>
    public Task<ApiResponse<SavingsAnalysisDto>> GetSavingsAnalysisAsync(
        Guid logId,
        CancellationToken ct = default)
        => GetAsync<SavingsAnalysisDto>($"logs/{logId}/savings", ct);

    /// <inheritdoc/>
    public Task<ApiResponse<TransactionRecordDto>> OverrideCategoryAsync(
        Guid transactionId,
        string category,
        string? subCategory,
        CancellationToken ct = default)
        => PutAsync<object, TransactionRecordDto>(
            $"transactions/{transactionId}/category",
            new { Category = category, SubCategory = subCategory },
            ct);
}
