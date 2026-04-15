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

public class AdminApplicationsApiClientTests : IDisposable
{
    private readonly MockHttpMessageHandler _mockHttp;
    private readonly HttpClient _httpClient;
    private readonly Mock<ILogger<AdminApplicationsApiClient>> _mockLogger;
    private readonly AdminApplicationsApiClient _apiClient;

    public AdminApplicationsApiClientTests()
    {
        _mockHttp = new MockHttpMessageHandler();
        _httpClient = _mockHttp.ToHttpClient();
        _httpClient.BaseAddress = new Uri("https://api.test.com");

        _mockLogger = new Mock<ILogger<AdminApplicationsApiClient>>();
        _apiClient = new AdminApplicationsApiClient(_httpClient, _mockLogger.Object);
    }

    public void Dispose()
    {
        _httpClient?.Dispose();
        _mockHttp?.Dispose();
        GC.SuppressFinalize(this);
    }

    // ── GetApplicationFullReviewAsync ─────────────────────────────────────────

    [Fact]
    public async Task GetApplicationFullReviewAsync_ShouldReturnSuccess()
    {
        var appId = Guid.NewGuid();
        var dto = new ApplicationReviewDto
        {
            Applicant = new ApplicantInfoDto
            {
                BorrowerId = Guid.NewGuid(),
                FullName = "Test Borrower",
                Email = "borrower@test.com",
                Phone = "9876543210",
                KycStatus = KycStatus.Verified
            },
            Financial = new FinancialInfoDto
            {
                DeclaredMonthlyIncome = 75_000m,
                BankStatementUploaded = true
            },
            AiAssessment = new AiAssessmentDto
            {
                VelocityScore = 780m,
                RiskLevel = RiskLevel.Low
            },
            Application = new ApplicationDetailsDto
            {
                ApplicationId = appId,
                LoanProductName = "Personal Loan",
                RequestedAmount = 500_000m,
                TenureMonths = 24,
                CurrentStatus = ApplicationStatus.UnderReview
            }
        };
        var apiResponse = ApiResponse<ApplicationReviewDto>.Ok(dto);

        _mockHttp
            .When($"https://api.test.com/api/v1/admin/applications/{appId}/review")
            .Respond("application/json", JsonSerializer.Serialize(apiResponse));

        var result = await _apiClient.GetApplicationFullReviewAsync(appId);

        result.Success.Should().BeTrue();
        result.Data!.Applicant.FullName.Should().Be("Test Borrower");
        result.Data.AiAssessment.VelocityScore.Should().Be(780m);
    }

    [Fact]
    public async Task GetApplicationFullReviewAsync_ShouldThrowOn404()
    {
        var appId = Guid.NewGuid();
        _mockHttp
            .When($"https://api.test.com/api/v1/admin/applications/{appId}/review")
            .Respond(System.Net.HttpStatusCode.NotFound, "application/json",
                JsonSerializer.Serialize(ApiResponse<object>.Fail("Application not found")));

        await FluentActions.Invoking(() =>
            _apiClient.GetApplicationFullReviewAsync(appId))
            .Should().ThrowAsync<ResourceNotFoundException>();
    }

    // ── BatchReviewAsync ──────────────────────────────────────────────────────

    [Fact]
    public async Task BatchReviewAsync_ShouldReturnSuccess()
    {
        var dto = new BatchReviewResultDto
        {
            TotalRequested = 3,
            Succeeded = 3,
            Failed = 0,
            Results =
            [
                new BatchReviewItemResultDto { ApplicationId = Guid.NewGuid(), Success = true },
                new BatchReviewItemResultDto { ApplicationId = Guid.NewGuid(), Success = true },
                new BatchReviewItemResultDto { ApplicationId = Guid.NewGuid(), Success = true }
            ]
        };
        var apiResponse = ApiResponse<BatchReviewResultDto>.Ok(dto);

        _mockHttp
            .When("https://api.test.com/api/v1/admin/applications/batch-review")
            .Respond("application/json", JsonSerializer.Serialize(apiResponse));

        var request = new BatchReviewRequest
        {
            ApplicationIds = [Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid()],
            Decision = ApplicationReviewDecision.Approve,
            Notes = "Batch approved after review"
        };
        var result = await _apiClient.BatchReviewAsync(request);

        result.Success.Should().BeTrue();
        result.Data!.Succeeded.Should().Be(3);
        result.Data.Failed.Should().Be(0);
    }

    [Fact]
    public async Task BatchReviewAsync_ShouldThrowValidationOnTooLargeRequest()
    {
        _mockHttp
            .When("https://api.test.com/api/v1/admin/applications/batch-review")
            .Respond(System.Net.HttpStatusCode.BadRequest, "application/json",
                JsonSerializer.Serialize(ApiResponse<object>.Fail("Batch size exceeds maximum of 50")));

        var request = new BatchReviewRequest
        {
            ApplicationIds = Enumerable.Range(0, 100).Select(_ => Guid.NewGuid()).ToList(),
            Decision = ApplicationReviewDecision.Reject
        };

        await FluentActions.Invoking(() => _apiClient.BatchReviewAsync(request))
            .Should().ThrowAsync<ValidationException>();
    }

    // ── AssignApplicationAsync ────────────────────────────────────────────────

    [Fact]
    public async Task AssignApplicationAsync_ShouldReturnSuccess()
    {
        var appId = Guid.NewGuid();
        var adminId = Guid.NewGuid();
        var dto = new ApplicationAssignmentDto
        {
            ApplicationId = appId,
            AssignedToAdminId = adminId,
            AssignedToAdminName = "Reviewer Admin",
            AssignedAt = DateTime.UtcNow
        };
        var apiResponse = ApiResponse<ApplicationAssignmentDto>.Ok(dto);

        _mockHttp
            .When($"https://api.test.com/api/v1/admin/applications/{appId}/assign")
            .Respond("application/json", JsonSerializer.Serialize(apiResponse));

        var request = new AssignApplicationRequest
        {
            AdminUserId = adminId,
            Notes = "Assigned for priority review"
        };
        var result = await _apiClient.AssignApplicationAsync(appId, request);

        result.Success.Should().BeTrue();
        result.Data!.AssignedToAdminId.Should().Be(adminId);
        result.Data.AssignedToAdminName.Should().Be("Reviewer Admin");
    }

    [Fact]
    public async Task AssignApplicationAsync_ShouldThrowConflictOn409()
    {
        var appId = Guid.NewGuid();
        _mockHttp
            .When($"https://api.test.com/api/v1/admin/applications/{appId}/assign")
            .Respond(System.Net.HttpStatusCode.Conflict, "application/json",
                JsonSerializer.Serialize(ApiResponse<object>.Fail("Already assigned to this reviewer")));

        var request = new AssignApplicationRequest { AdminUserId = Guid.NewGuid() };

        await FluentActions.Invoking(() =>
            _apiClient.AssignApplicationAsync(appId, request))
            .Should().ThrowAsync<ConflictException>();
    }

    // ── RequestInfoAsync ──────────────────────────────────────────────────────

    [Fact]
    public async Task RequestInfoAsync_ShouldReturnSuccess()
    {
        var appId = Guid.NewGuid();
        var dto = new RequestInfoResultDto
        {
            ApplicationId = appId,
            NewStatus = ApplicationStatus.UnderReview,
            RequestedDocuments = ["SalarySlip", "BankStatement"],
            ResponseDeadline = DateTime.UtcNow.AddDays(7),
            NotificationSent = true
        };
        var apiResponse = ApiResponse<RequestInfoResultDto>.Ok(dto);

        _mockHttp
            .When($"https://api.test.com/api/v1/admin/applications/{appId}/request-info")
            .Respond("application/json", JsonSerializer.Serialize(apiResponse));

        var request = new RequestInfoRequest
        {
            RequestedDocumentTypes = ["SalarySlip", "BankStatement"],
            Message = "Please upload latest salary slip and bank statement",
            ResponseDeadlineDays = 7
        };
        var result = await _apiClient.RequestInfoAsync(appId, request);

        result.Success.Should().BeTrue();
        result.Data!.NotificationSent.Should().BeTrue();
        result.Data.RequestedDocuments.Should().HaveCount(2);
    }

    [Fact]
    public async Task RequestInfoAsync_ShouldThrowValidationOn400()
    {
        var appId = Guid.NewGuid();
        _mockHttp
            .When($"https://api.test.com/api/v1/admin/applications/{appId}/request-info")
            .Respond(System.Net.HttpStatusCode.BadRequest, "application/json",
                JsonSerializer.Serialize(ApiResponse<object>.Fail("At least one document type is required")));

        var request = new RequestInfoRequest
        {
            RequestedDocumentTypes = [],
            ResponseDeadlineDays = 7
        };

        await FluentActions.Invoking(() =>
            _apiClient.RequestInfoAsync(appId, request))
            .Should().ThrowAsync<ValidationException>();
    }
}
