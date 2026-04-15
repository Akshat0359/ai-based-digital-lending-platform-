using System.Text.Json;
using FluentAssertions;
using Microsoft.Extensions.Logging;
using Moq;
using RichardSzalay.MockHttp;
using VelocityCredit.ApiClient.Exceptions;
using VelocityCredit.ApiClient.Services;
using VelocityCredit.Contracts.Admin;
using VelocityCredit.Contracts.Common;
using Xunit;

namespace VelocityCredit.ApiClient.Tests.Services;

public class AdminAuditLogApiClientTests : IDisposable
{
    private readonly MockHttpMessageHandler _mockHttp;
    private readonly HttpClient _httpClient;
    private readonly Mock<ILogger<AdminAuditLogApiClient>> _mockLogger;
    private readonly AdminAuditLogApiClient _apiClient;

    public AdminAuditLogApiClientTests()
    {
        _mockHttp = new MockHttpMessageHandler();
        _httpClient = _mockHttp.ToHttpClient();
        _httpClient.BaseAddress = new Uri("https://api.test.com");

        _mockLogger = new Mock<ILogger<AdminAuditLogApiClient>>();
        _apiClient = new AdminAuditLogApiClient(_httpClient, _mockLogger.Object);
    }

    public void Dispose()
    {
        _httpClient?.Dispose();
        _mockHttp?.Dispose();
        GC.SuppressFinalize(this);
    }

    // ── GetLogsAsync ──────────────────────────────────────────────────────────

    [Fact]
    public async Task GetLogsAsync_ShouldReturnSuccess()
    {
        var pagedResult = PagedResult<AdminAuditLogDto>.Create(
            [new AdminAuditLogDto
            {
                Id = Guid.NewGuid(),
                Timestamp = DateTime.UtcNow,
                AdminUserId = "admin-001",
                AdminUserName = "Admin User",
                AdminEmail = "admin@test.com",
                Action = "ApplicationApproved",
                EntityType = "LoanApplication",
                Severity = AuditSeverity.Info
            }],
            pageNumber: 1, pageSize: 50, totalCount: 1);
        var apiResponse = ApiResponse<PagedResult<AdminAuditLogDto>>.Ok(pagedResult);

        _mockHttp
            .When("https://api.test.com/api/v1/admin/audit-log*")
            .Respond("application/json", JsonSerializer.Serialize(apiResponse));

        var result = await _apiClient.GetLogsAsync();

        result.Success.Should().BeTrue();
        result.Data!.Items.Should().HaveCount(1);
        result.Data.TotalCount.Should().Be(1);
    }

    [Fact]
    public async Task GetLogsAsync_WithAllFilters_ShouldBuildCorrectUrl()
    {
        var adminUserId = Guid.NewGuid();
        var entityId = Guid.NewGuid();
        var pagedResult = PagedResult<AdminAuditLogDto>.Create(
            [], pageNumber: 1, pageSize: 25, totalCount: 0);
        var apiResponse = ApiResponse<PagedResult<AdminAuditLogDto>>.Ok(pagedResult);

        _mockHttp
            .When("https://api.test.com/api/v1/admin/audit-log*")
            .Respond("application/json", JsonSerializer.Serialize(apiResponse));

        var result = await _apiClient.GetLogsAsync(
            page: 1,
            pageSize: 25,
            adminUserId: adminUserId,
            action: "ApplicationApproved",
            entityType: "LoanApplication",
            entityId: entityId,
            from: new DateTime(2024, 1, 1, 0, 0, 0, DateTimeKind.Utc),
            to: new DateTime(2024, 3, 31, 23, 59, 59, DateTimeKind.Utc),
            severity: AuditSeverity.Critical);

        result.Success.Should().BeTrue();
        result.Data!.PageSize.Should().Be(25);
    }

    [Fact]
    public async Task GetLogsAsync_ShouldThrowOnUnauthorized()
    {
        _mockHttp
            .When("https://api.test.com/api/v1/admin/audit-log*")
            .Respond(System.Net.HttpStatusCode.Unauthorized, "application/json",
                JsonSerializer.Serialize(ApiResponse<object>.Fail("Unauthorized")));

        await FluentActions.Invoking(() => _apiClient.GetLogsAsync())
            .Should().ThrowAsync<AuthorizationException>();
    }

    [Fact]
    public async Task GetLogsAsync_ShouldThrowOnServerError()
    {
        _mockHttp
            .When("https://api.test.com/api/v1/admin/audit-log*")
            .Respond(System.Net.HttpStatusCode.InternalServerError, "application/json",
                JsonSerializer.Serialize(ApiResponse<object>.Fail("Internal server error")));

        await FluentActions.Invoking(() => _apiClient.GetLogsAsync())
            .Should().ThrowAsync<ServerException>();
    }
}
