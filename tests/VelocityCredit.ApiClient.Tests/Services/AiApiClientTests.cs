using System.Text.Json;
using FluentAssertions;
using Microsoft.Extensions.Logging;
using Moq;
using RichardSzalay.MockHttp;
using VelocityCredit.ApiClient.Exceptions;
using VelocityCredit.ApiClient.Services;
using VelocityCredit.Contracts.AI;
using VelocityCredit.Contracts.Common;
using Xunit;

namespace VelocityCredit.ApiClient.Tests.Services;

public class AiApiClientTests : IDisposable
{
    private readonly MockHttpMessageHandler _mockHttp;
    private readonly HttpClient _httpClient;
    private readonly Mock<ILogger<AiApiClient>> _mockLogger;
    private readonly AiApiClient _apiClient;

    public AiApiClientTests()
    {
        _mockHttp = new MockHttpMessageHandler();
        _httpClient = _mockHttp.ToHttpClient();
        _httpClient.BaseAddress = new Uri("https://api.test.com");

        _mockLogger = new Mock<ILogger<AiApiClient>>();
        _apiClient = new AiApiClient(_httpClient, _mockLogger.Object);
    }

    public void Dispose()
    {
        _httpClient?.Dispose();
        _mockHttp?.Dispose();
        GC.SuppressFinalize(this);
    }

    // ── GetCreditScoreAsync ───────────────────────────────────────────────────

    [Fact]
    public async Task GetCreditScoreAsync_ShouldReturnSuccess()
    {
        var dto = new CreditScoreResponseDto
        {
            AssessmentId = Guid.NewGuid(),
            VelocityScore = 742,
            RiskLevel = "Low"
        };
        var apiResponse = ApiResponse<CreditScoreResponseDto>.Ok(dto);

        _mockHttp
            .When("https://api.test.com/api/v1/ai/credit-score")
            .Respond("application/json", JsonSerializer.Serialize(apiResponse));

        var request = new GetCreditScoreRequest
        {
            BorrowerId = Guid.NewGuid(),
            LoanProductId = Guid.NewGuid(),
            LoanAmount = 500_000
        };
        var result = await _apiClient.GetCreditScoreAsync(request);

        result.Success.Should().BeTrue();
        result.Data!.VelocityScore.Should().Be(742);
    }

    [Fact]
    public async Task GetCreditScoreAsync_ShouldThrowOnBadRequest()
    {
        _mockHttp
            .When("https://api.test.com/api/v1/ai/credit-score")
            .Respond(System.Net.HttpStatusCode.BadRequest, "application/json",
                JsonSerializer.Serialize(ApiResponse<object>.Fail("Borrower not found.")));

        var request = new GetCreditScoreRequest { BorrowerId = Guid.NewGuid() };

        await FluentActions.Invoking(() => _apiClient.GetCreditScoreAsync(request))
            .Should().ThrowAsync<ValidationException>();
    }

    // ── GetCreditAssessmentByBorrowerAsync ────────────────────────────────────

    [Fact]
    public async Task GetCreditAssessmentByBorrowerAsync_ShouldReturnSuccess()
    {
        var borrowerId = Guid.NewGuid();
        var dto = new CreditAssessmentDto { Id = Guid.NewGuid(), VelocityScore = 800 };
        var apiResponse = ApiResponse<CreditAssessmentDto>.Ok(dto);

        _mockHttp
            .When($"https://api.test.com/api/v1/ai/credit-score/{borrowerId}")
            .Respond("application/json", JsonSerializer.Serialize(apiResponse));

        var result = await _apiClient.GetCreditAssessmentByBorrowerAsync(borrowerId);

        result.Success.Should().BeTrue();
        result.Data!.VelocityScore.Should().Be(800);
    }

    [Fact]
    public async Task GetCreditAssessmentByBorrowerAsync_ShouldThrowOn404()
    {
        var borrowerId = Guid.NewGuid();
        _mockHttp
            .When($"https://api.test.com/api/v1/ai/credit-score/{borrowerId}")
            .Respond(System.Net.HttpStatusCode.NotFound, "application/json",
                JsonSerializer.Serialize(ApiResponse<object>.Fail("Not found")));

        await FluentActions.Invoking(() =>
            _apiClient.GetCreditAssessmentByBorrowerAsync(borrowerId))
            .Should().ThrowAsync<ResourceNotFoundException>();
    }

    // ── GetRecommendationsAsync ───────────────────────────────────────────────

    [Fact]
    public async Task GetRecommendationsAsync_ShouldReturnSuccess()
    {
        var borrowerId = Guid.NewGuid();
        var dto = new LoanRecommendationResponseDto { BorrowerId = borrowerId };
        var apiResponse = ApiResponse<LoanRecommendationResponseDto>.Ok(dto);

        _mockHttp
            .When($"https://api.test.com/api/v1/ai/recommendations/{borrowerId}")
            .Respond("application/json", JsonSerializer.Serialize(apiResponse));

        var result = await _apiClient.GetRecommendationsAsync(borrowerId);

        result.Success.Should().BeTrue();
    }

    // ── GetAnomalyAlertsAsync ─────────────────────────────────────────────────

    [Fact]
    public async Task GetAnomalyAlertsAsync_ShouldReturnSuccess()
    {
        var borrowerId = Guid.NewGuid();
        var apiResponse = ApiResponse<List<AnomalyAlertDto>>.Ok([]);

        _mockHttp
            .When($"https://api.test.com/api/v1/ai/anomalies/{borrowerId}*")
            .Respond("application/json", JsonSerializer.Serialize(apiResponse));

        var result = await _apiClient.GetAnomalyAlertsAsync(borrowerId);

        result.Success.Should().BeTrue();
    }

    // ── DismissAnomalyAlertAsync ──────────────────────────────────────────────

    [Fact]
    public async Task DismissAnomalyAlertAsync_ShouldReturnSuccess()
    {
        var alertId = Guid.NewGuid();
        var apiResponse = ApiResponse<bool>.Ok(true);

        _mockHttp
            .When($"https://api.test.com/api/v1/ai/anomalies/{alertId}/dismiss")
            .Respond("application/json", JsonSerializer.Serialize(apiResponse));

        var request = new DismissAnomalyAlertRequest { DismissalReason = "False positive" };
        var result = await _apiClient.DismissAnomalyAlertAsync(alertId, request);

        result.Success.Should().BeTrue();
        result.Data.Should().BeTrue();
    }

    // ── GetFinancialHealthAsync ───────────────────────────────────────────────

    [Fact]
    public async Task GetFinancialHealthAsync_ShouldReturnSuccess()
    {
        var borrowerId = Guid.NewGuid();
        var dto = new FinancialHealthResponseDto { BorrowerId = borrowerId, HealthScore = 62 };
        var apiResponse = ApiResponse<FinancialHealthResponseDto>.Ok(dto);

        _mockHttp
            .When($"https://api.test.com/api/v1/ai/financial-health/{borrowerId}")
            .Respond("application/json", JsonSerializer.Serialize(apiResponse));

        var result = await _apiClient.GetFinancialHealthAsync(borrowerId);

        result.Success.Should().BeTrue();
        result.Data!.HealthScore.Should().Be(62);
    }

    [Fact]
    public async Task GetFinancialHealthAsync_ShouldThrowOn500()
    {
        var borrowerId = Guid.NewGuid();
        _mockHttp
            .When($"https://api.test.com/api/v1/ai/financial-health/{borrowerId}")
            .Respond(System.Net.HttpStatusCode.InternalServerError, "application/json",
                JsonSerializer.Serialize(ApiResponse<object>.Fail("Internal error")));

        await FluentActions.Invoking(() =>
            _apiClient.GetFinancialHealthAsync(borrowerId))
            .Should().ThrowAsync<ServerException>();
    }

    // ── GetCreditAssessmentByApplicationAsync ─────────────────────────────────

    [Fact]
    public async Task GetCreditAssessmentByApplicationAsync_ShouldReturnSuccess()
    {
        var appId = Guid.NewGuid();
        var dto = new CreditAssessmentDto { Id = Guid.NewGuid() };
        var apiResponse = ApiResponse<CreditAssessmentDto>.Ok(dto);

        _mockHttp
            .When($"https://api.test.com/api/v1/ai/credit-score/application/{appId}")
            .Respond("application/json", JsonSerializer.Serialize(apiResponse));

        var result = await _apiClient.GetCreditAssessmentByApplicationAsync(appId);

        result.Success.Should().BeTrue();
    }
}
