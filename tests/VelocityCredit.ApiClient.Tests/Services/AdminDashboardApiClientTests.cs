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

public class AdminDashboardApiClientTests : IDisposable
{
    private readonly MockHttpMessageHandler _mockHttp;
    private readonly HttpClient _httpClient;
    private readonly Mock<ILogger<AdminDashboardApiClient>> _mockLogger;
    private readonly AdminDashboardApiClient _apiClient;

    public AdminDashboardApiClientTests()
    {
        _mockHttp = new MockHttpMessageHandler();
        _httpClient = _mockHttp.ToHttpClient();
        _httpClient.BaseAddress = new Uri("https://api.test.com");

        _mockLogger = new Mock<ILogger<AdminDashboardApiClient>>();
        _apiClient = new AdminDashboardApiClient(_httpClient, _mockLogger.Object);
    }

    public void Dispose()
    {
        _httpClient?.Dispose();
        _mockHttp?.Dispose();
        GC.SuppressFinalize(this);
    }

    // ── GetStatsAsync ─────────────────────────────────────────────────────────

    [Fact]
    public async Task GetStatsAsync_ShouldReturnSuccess()
    {
        var dto = new DashboardStatsDto
        {
            TotalRegisteredUsers = 1200,
            ActiveLoansCount = 350,
            TotalDisbursedAmount = 50_000_000m,
            CollectionEfficiency = 94.5m,
            SnapshotGeneratedAt = DateTime.UtcNow
        };
        var apiResponse = ApiResponse<DashboardStatsDto>.Ok(dto);

        _mockHttp
            .When("https://api.test.com/api/v1/admin/dashboard/stats")
            .Respond("application/json", JsonSerializer.Serialize(apiResponse));

        var result = await _apiClient.GetStatsAsync();

        result.Success.Should().BeTrue();
        result.Data!.TotalRegisteredUsers.Should().Be(1200);
        result.Data.ActiveLoansCount.Should().Be(350);
        result.Data.CollectionEfficiency.Should().Be(94.5m);
    }

    [Fact]
    public async Task GetStatsAsync_ShouldThrowOnServerError()
    {
        _mockHttp
            .When("https://api.test.com/api/v1/admin/dashboard/stats")
            .Respond(System.Net.HttpStatusCode.InternalServerError, "application/json",
                JsonSerializer.Serialize(ApiResponse<object>.Fail("Internal error")));

        await FluentActions.Invoking(() => _apiClient.GetStatsAsync())
            .Should().ThrowAsync<ServerException>();
    }

    // ── GetChartDataAsync ─────────────────────────────────────────────────────

    [Fact]
    public async Task GetChartDataAsync_ShouldReturnSuccess()
    {
        var dto = new ChartDataDto
        {
            ChartType = "bar",
            Title = "Application Funnel",
            Labels = ["Submitted", "Approved", "Disbursed"],
            Datasets = [new ChartDatasetDto { Label = "Count", Data = [100, 60, 40] }]
        };
        var apiResponse = ApiResponse<ChartDataDto>.Ok(dto);

        _mockHttp
            .When($"https://api.test.com/api/v1/admin/dashboard/charts/{DashboardChartMetric.ApplicationFunnel}*")
            .Respond("application/json", JsonSerializer.Serialize(apiResponse));

        var result = await _apiClient.GetChartDataAsync(
            DashboardChartMetric.ApplicationFunnel, ChartPeriod.Monthly);

        result.Success.Should().BeTrue();
        result.Data!.ChartType.Should().Be("bar");
        result.Data.Labels.Should().HaveCount(3);
    }

    [Fact]
    public async Task GetChartDataAsync_ShouldReturnSuccessWithDateParams()
    {
        var dto = new ChartDataDto
        {
            ChartType = "line",
            Title = "Monthly Disbursement",
            Labels = ["Jan", "Feb"],
            Datasets = [new ChartDatasetDto { Label = "Amount", Data = [1000, 2000] }]
        };
        var apiResponse = ApiResponse<ChartDataDto>.Ok(dto);

        _mockHttp
            .When($"https://api.test.com/api/v1/admin/dashboard/charts/{DashboardChartMetric.MonthlyDisbursement}*")
            .Respond("application/json", JsonSerializer.Serialize(apiResponse));

        var result = await _apiClient.GetChartDataAsync(
            DashboardChartMetric.MonthlyDisbursement,
            ChartPeriod.Monthly,
            new DateOnly(2024, 1, 1),
            new DateOnly(2024, 6, 30));

        result.Success.Should().BeTrue();
        result.Data!.Title.Should().Be("Monthly Disbursement");
    }

    [Fact]
    public async Task GetChartDataAsync_ShouldThrowOn404()
    {
        _mockHttp
            .When($"https://api.test.com/api/v1/admin/dashboard/charts/{DashboardChartMetric.RevenueBreakdown}*")
            .Respond(System.Net.HttpStatusCode.NotFound, "application/json",
                JsonSerializer.Serialize(ApiResponse<object>.Fail("Chart not found")));

        await FluentActions.Invoking(() =>
            _apiClient.GetChartDataAsync(DashboardChartMetric.RevenueBreakdown))
            .Should().ThrowAsync<ResourceNotFoundException>();
    }

    // ── RefreshAsync ──────────────────────────────────────────────────────────

    [Fact]
    public async Task RefreshAsync_ShouldReturnSuccess()
    {
        var dto = new DashboardRefreshResultDto
        {
            Accepted = true,
            EstimatedCompletionAt = DateTime.UtcNow.AddSeconds(30)
        };
        var apiResponse = ApiResponse<DashboardRefreshResultDto>.Ok(dto);

        _mockHttp
            .When("https://api.test.com/api/v1/admin/dashboard/refresh")
            .Respond("application/json", JsonSerializer.Serialize(apiResponse));

        var result = await _apiClient.RefreshAsync();

        result.Success.Should().BeTrue();
        result.Data!.Accepted.Should().BeTrue();
    }

    [Fact]
    public async Task RefreshAsync_ShouldThrowRateLimitExceededOn429()
    {
        _mockHttp
            .When("https://api.test.com/api/v1/admin/dashboard/refresh")
            .Respond(System.Net.HttpStatusCode.TooManyRequests, "application/json",
                JsonSerializer.Serialize(ApiResponse<object>.Fail("Rate limit exceeded")));

        await FluentActions.Invoking(() => _apiClient.RefreshAsync())
            .Should().ThrowAsync<RateLimitExceededException>();
    }
}
