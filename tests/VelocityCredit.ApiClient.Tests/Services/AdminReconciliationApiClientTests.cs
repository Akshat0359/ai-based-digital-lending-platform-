using System.Text.Json;
using FluentAssertions;
using Microsoft.Extensions.Logging;
using Moq;
using RichardSzalay.MockHttp;
using VelocityCredit.ApiClient.Exceptions;
using VelocityCredit.ApiClient.Services;
using VelocityCredit.Contracts.Admin;
using VelocityCredit.Contracts.Common;
using VelocityCredit.Domain.Enums;
using Xunit;

namespace VelocityCredit.ApiClient.Tests.Services;

public class AdminReconciliationApiClientTests : IDisposable
{
    private readonly MockHttpMessageHandler _mockHttp;
    private readonly HttpClient _httpClient;
    private readonly Mock<ILogger<AdminReconciliationApiClient>> _mockLogger;
    private readonly AdminReconciliationApiClient _apiClient;

    public AdminReconciliationApiClientTests()
    {
        _mockHttp = new MockHttpMessageHandler();
        _httpClient = _mockHttp.ToHttpClient();
        _httpClient.BaseAddress = new Uri("https://api.test.com");

        _mockLogger = new Mock<ILogger<AdminReconciliationApiClient>>();
        _apiClient = new AdminReconciliationApiClient(_httpClient, _mockLogger.Object);
    }

    public void Dispose()
    {
        _httpClient?.Dispose();
        _mockHttp?.Dispose();
        GC.SuppressFinalize(this);
    }

    // ── GetReportsAsync ───────────────────────────────────────────────────────

    [Fact]
    public async Task GetReportsAsync_ShouldReturnSuccess()
    {
        var pagedResult = PagedResult<ReconciliationReportSummaryDto>.Create(
            [new ReconciliationReportSummaryDto
            {
                Id = Guid.NewGuid(),
                Status = ReconciliationReportStatus.Completed,
                TotalPayments = 500,
                MatchedCount = 480,
                MatchRate = 96m
            }],
            pageNumber: 1, pageSize: 20, totalCount: 1);
        var apiResponse = ApiResponse<PagedResult<ReconciliationReportSummaryDto>>.Ok(pagedResult);

        _mockHttp
            .When("https://api.test.com/api/v1/admin/reconciliation/reports*")
            .Respond("application/json", JsonSerializer.Serialize(apiResponse));

        var result = await _apiClient.GetReportsAsync();

        result.Success.Should().BeTrue();
        result.Data!.Items.Should().HaveCount(1);
        result.Data.TotalCount.Should().Be(1);
    }

    [Fact]
    public async Task GetReportsAsync_WithFilters_ShouldBuildCorrectUrl()
    {
        var pagedResult = PagedResult<ReconciliationReportSummaryDto>.Create(
            [], pageNumber: 2, pageSize: 10, totalCount: 0);
        var apiResponse = ApiResponse<PagedResult<ReconciliationReportSummaryDto>>.Ok(pagedResult);

        _mockHttp
            .When("https://api.test.com/api/v1/admin/reconciliation/reports*")
            .Respond("application/json", JsonSerializer.Serialize(apiResponse));

        var result = await _apiClient.GetReportsAsync(
            page: 2,
            pageSize: 10,
            status: ReconciliationReportStatus.Completed,
            from: new DateOnly(2024, 1, 1),
            to: new DateOnly(2024, 3, 31));

        result.Success.Should().BeTrue();
        result.Data!.PageNumber.Should().Be(2);
    }

    // ── GetReportDetailAsync ──────────────────────────────────────────────────

    [Fact]
    public async Task GetReportDetailAsync_ShouldReturnSuccess()
    {
        var reportId = Guid.NewGuid();
        var dto = new ReconciliationReportDetailDto
        {
            Id = reportId,
            Status = ReconciliationReportStatus.Completed,
            TotalPayments = 200,
            MatchedCount = 190,
            MatchRate = 95m
        };
        var apiResponse = ApiResponse<ReconciliationReportDetailDto>.Ok(dto);

        _mockHttp
            .When($"https://api.test.com/api/v1/admin/reconciliation/reports/{reportId}*")
            .Respond("application/json", JsonSerializer.Serialize(apiResponse));

        var result = await _apiClient.GetReportDetailAsync(reportId);

        result.Success.Should().BeTrue();
        result.Data!.Id.Should().Be(reportId);
        result.Data.MatchRate.Should().Be(95m);
    }

    [Fact]
    public async Task GetReportDetailAsync_ShouldThrowOn404()
    {
        var reportId = Guid.NewGuid();
        _mockHttp
            .When($"https://api.test.com/api/v1/admin/reconciliation/reports/{reportId}*")
            .Respond(System.Net.HttpStatusCode.NotFound, "application/json",
                JsonSerializer.Serialize(ApiResponse<object>.Fail("Report not found")));

        await FluentActions.Invoking(() =>
            _apiClient.GetReportDetailAsync(reportId))
            .Should().ThrowAsync<ResourceNotFoundException>();
    }

    // ── RunReconciliationAsync ────────────────────────────────────────────────

    [Fact]
    public async Task RunReconciliationAsync_ShouldReturnSuccess()
    {
        var dto = new ReconciliationRunResultDto
        {
            ReportId = Guid.NewGuid(),
            Status = ReconciliationReportStatus.InProgress,
            EstimatedCompletionAt = DateTime.UtcNow.AddMinutes(5)
        };
        var apiResponse = ApiResponse<ReconciliationRunResultDto>.Ok(dto);

        _mockHttp
            .When("https://api.test.com/api/v1/admin/reconciliation/reports/run")
            .Respond("application/json", JsonSerializer.Serialize(apiResponse));

        var request = new RunReconciliationRequest
        {
            PeriodStart = new DateOnly(2024, 1, 1),
            PeriodEnd = new DateOnly(2024, 1, 31),
            IncludeSettlementData = true
        };
        var result = await _apiClient.RunReconciliationAsync(request);

        result.Success.Should().BeTrue();
        result.Data!.Status.Should().Be(ReconciliationReportStatus.InProgress);
    }

    [Fact]
    public async Task RunReconciliationAsync_ShouldThrowConflictOn409()
    {
        _mockHttp
            .When("https://api.test.com/api/v1/admin/reconciliation/reports/run")
            .Respond(System.Net.HttpStatusCode.Conflict, "application/json",
                JsonSerializer.Serialize(ApiResponse<object>.Fail("Reconciliation already in progress")));

        var request = new RunReconciliationRequest
        {
            PeriodStart = new DateOnly(2024, 1, 1),
            PeriodEnd = new DateOnly(2024, 1, 31)
        };

        await FluentActions.Invoking(() => _apiClient.RunReconciliationAsync(request))
            .Should().ThrowAsync<ConflictException>();
    }

    [Fact]
    public async Task RunReconciliationAsync_ShouldThrowValidationOn422()
    {
        _mockHttp
            .When("https://api.test.com/api/v1/admin/reconciliation/reports/run")
            .Respond(System.Net.HttpStatusCode.UnprocessableEntity, "application/json",
                JsonSerializer.Serialize(ApiResponse<object>.Fail("Invalid date range")));

        var request = new RunReconciliationRequest
        {
            PeriodStart = new DateOnly(2024, 6, 1),
            PeriodEnd = new DateOnly(2024, 1, 1)
        };

        await FluentActions.Invoking(() => _apiClient.RunReconciliationAsync(request))
            .Should().ThrowAsync<ValidationException>();
    }

    // ── ResolveItemAsync ──────────────────────────────────────────────────────

    [Fact]
    public async Task ResolveItemAsync_ShouldReturnSuccess()
    {
        var itemId = Guid.NewGuid();
        var dto = new ResolveReconciliationItemResultDto
        {
            Id = itemId,
            MatchStatus = ReconciliationMatchStatus.AmountMismatch,
            Resolution = ReconciliationResolution.ManuallyVerified,
            ResolvedBy = "admin@test.com",
            ResolvedAt = DateTime.UtcNow
        };
        var apiResponse = ApiResponse<ResolveReconciliationItemResultDto>.Ok(dto);

        _mockHttp
            .When($"https://api.test.com/api/v1/admin/reconciliation/items/{itemId}/resolve")
            .Respond("application/json", JsonSerializer.Serialize(apiResponse));

        var request = new ResolveReconciliationItemRequest
        {
            Resolution = ReconciliationResolution.ManuallyVerified,
            Notes = "Verified with bank statement"
        };
        var result = await _apiClient.ResolveItemAsync(itemId, request);

        result.Success.Should().BeTrue();
        result.Data!.Resolution.Should().Be(ReconciliationResolution.ManuallyVerified);
    }

    [Fact]
    public async Task ResolveItemAsync_ShouldThrowConflictWhenAlreadyResolved()
    {
        var itemId = Guid.NewGuid();
        _mockHttp
            .When($"https://api.test.com/api/v1/admin/reconciliation/items/{itemId}/resolve")
            .Respond(System.Net.HttpStatusCode.Conflict, "application/json",
                JsonSerializer.Serialize(ApiResponse<object>.Fail("Item already resolved")));

        var request = new ResolveReconciliationItemRequest
        {
            Resolution = ReconciliationResolution.Ignored
        };

        await FluentActions.Invoking(() => _apiClient.ResolveItemAsync(itemId, request))
            .Should().ThrowAsync<ConflictException>();
    }

    // ── UploadSettlementAsync ─────────────────────────────────────────────────

    [Fact]
    public async Task UploadSettlementAsync_ShouldReturnSuccess()
    {
        var dto = new SettlementUploadResultDto
        {
            UploadId = Guid.NewGuid(),
            TotalRows = 100,
            ValidRows = 98,
            SkippedRows = 2,
            Warnings = ["Row 45: duplicate reference"]
        };
        var apiResponse = ApiResponse<SettlementUploadResultDto>.Ok(dto);

        _mockHttp
            .When("https://api.test.com/api/v1/admin/reconciliation/reports/upload-settlement")
            .Respond("application/json", JsonSerializer.Serialize(apiResponse));

        using var stream = new MemoryStream("settlement,data"u8.ToArray());
        var result = await _apiClient.UploadSettlementAsync(
            stream, "settlement_2024_01.csv", new DateOnly(2024, 1, 31));

        result.Success.Should().BeTrue();
        result.Data!.TotalRows.Should().Be(100);
        result.Data.ValidRows.Should().Be(98);
    }

    [Fact]
    public async Task UploadSettlementAsync_ShouldThrowOn422ForInvalidFile()
    {
        _mockHttp
            .When("https://api.test.com/api/v1/admin/reconciliation/reports/upload-settlement")
            .Respond(System.Net.HttpStatusCode.UnprocessableEntity, "application/json",
                JsonSerializer.Serialize(ApiResponse<object>.Fail("Invalid file format")));

        using var stream = new MemoryStream("bad data"u8.ToArray());

        await FluentActions.Invoking(() =>
            _apiClient.UploadSettlementAsync(stream, "bad.txt", new DateOnly(2024, 1, 31)))
            .Should().ThrowAsync<ValidationException>();
    }
}
