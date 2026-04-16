using System.Net;
using FluentAssertions;
using Microsoft.Extensions.Logging;
using Moq;
using RichardSzalay.MockHttp;
using VelocityCredit.AdminApiClient.Exceptions;
using VelocityCredit.AdminApiClient.Services;
using Xunit;

namespace VelocityCredit.AdminApiClient.Tests.Services;

public sealed class AdminReconciliationApiClientTests : IDisposable
{
    private readonly MockHttpMessageHandler _mockHttp;
    private readonly HttpClient _httpClient;
    private readonly Mock<ILogger<AdminReconciliationApiClient>> _mockLogger;
    private readonly AdminReconciliationApiClient _apiClient;

    public AdminReconciliationApiClientTests()
    {
        _mockHttp = new MockHttpMessageHandler();
        _httpClient = _mockHttp.ToHttpClient();
        _httpClient.BaseAddress = new Uri("https://admin-api.test.com");

        _mockLogger = new Mock<ILogger<AdminReconciliationApiClient>>();
        _apiClient = new AdminReconciliationApiClient(_httpClient, _mockLogger.Object);
    }

    public void Dispose()
    {
        _httpClient?.Dispose();
        _mockHttp?.Dispose();
        GC.SuppressFinalize(this);
    }

    [Fact]
    public async Task ExportReportAsync_ShouldReturnBytes_WhenSuccessful()
    {
        var reportId = Guid.NewGuid();
        var csvBytes = "id,status\n1,matched"u8.ToArray();

        _mockHttp
            .When($"https://admin-api.test.com/api/v1/admin/reconciliation/reports/{reportId}/export")
            .Respond("text/csv", new MemoryStream(csvBytes));

        var result = await _apiClient.ExportReportAsync(reportId);

        result.Should().NotBeEmpty();
        result.Should().BeEquivalentTo(csvBytes);
    }

    [Fact]
    public async Task ExportReportAsync_ShouldThrow_WhenNotFound()
    {
        var reportId = Guid.NewGuid();

        _mockHttp
            .When($"https://admin-api.test.com/api/v1/admin/reconciliation/reports/{reportId}/export")
            .Respond(HttpStatusCode.NotFound, "application/json",
                "{\"success\":false,\"message\":\"Report not found\"}");

        await FluentActions.Invoking(() => _apiClient.ExportReportAsync(reportId))
            .Should().ThrowAsync<ResourceNotFoundException>();
    }

    [Fact]
    public async Task ExportReportAsync_ShouldThrow_WhenServerError()
    {
        var reportId = Guid.NewGuid();

        _mockHttp
            .When($"https://admin-api.test.com/api/v1/admin/reconciliation/reports/{reportId}/export")
            .Respond(HttpStatusCode.InternalServerError, "application/json",
                "{\"success\":false,\"message\":\"Export handler not yet implemented.\"}");

        await FluentActions.Invoking(() => _apiClient.ExportReportAsync(reportId))
            .Should().ThrowAsync<ServerException>();
    }
}
