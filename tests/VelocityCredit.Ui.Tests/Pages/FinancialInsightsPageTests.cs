using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Bunit;
using FluentAssertions;
using Microsoft.Extensions.DependencyInjection;
using Moq;
using MudBlazor;
using MudBlazor.Services;
using VelocityCredit.ApiClient.Services;
using VelocityCredit.Contracts.AI;
using VelocityCredit.Contracts.Common;
using VelocityCredit.Contracts.Lending;
using VelocityCredit.Ui.Pages;
using VelocityCredit.Ui.Tests.TestInfrastructure;
using Xunit;

namespace VelocityCredit.Ui.Tests.Pages;

/// <summary>
/// Unit tests for the <see cref="FinancialInsights"/> page code-behind.
/// Verifies health loading, anomaly alerts, dismiss workflow, and computed properties.
/// </summary>
public sealed class FinancialInsightsPageTests : IDisposable
{
    private readonly TestContext _ctx;
    private readonly Mock<IAiApiClient> _aiApiMock;
    private readonly Mock<IBorrowerApiClient> _borrowerApiMock;

    private static readonly Guid TestBorrowerId = Guid.NewGuid();

    public FinancialInsightsPageTests()
    {
        _ctx = UiTestContextFactory.Create();
        _aiApiMock = new Mock<IAiApiClient>();
        _borrowerApiMock = new Mock<IBorrowerApiClient>();

        _ctx.Services.AddSingleton(_aiApiMock.Object);
        _ctx.Services.AddSingleton(_borrowerApiMock.Object);
        UiTestContextFactory.SetAuthenticatedUser(_ctx, "test-user");

        SetupDefaultBorrowerProfile();
    }

    public void Dispose() => _ctx.Dispose();

    // ── Helpers ───────────────────────────────────────────────────────────

    private void SetupDefaultBorrowerProfile()
    {
        _borrowerApiMock
            .Setup(x => x.GetProfileAsync(It.IsAny<CancellationToken>()))
            .ReturnsAsync(ApiResponse<BorrowerProfileDto>.Ok(new BorrowerProfileDto { Id = TestBorrowerId }));
    }

    private void SetupHealthSuccess(FinancialHealthResponseDto? health = null)
    {
        var dto = health ?? new FinancialHealthResponseDto
        {
            BorrowerId = TestBorrowerId,
            HealthCategory = "AtRisk",
            HealthScore = 62,
            DelinquencyProbability = 0.35f,
            Recommendations = ["Aim for 20% savings rate", "Reduce credit card utilization"],
            TopRiskFactors =
            [
                new RiskFactorDto { Feature = "credit_utilization", Contribution = 0.35f, Description = "Credit Utilization" },
                new RiskFactorDto { Feature = "past_due", Contribution = 0.28f, Description = "Past Due Payments" }
            ],
            SavingsRate = 0.08m,
            DtiRatio = 0.45m,
            AssessedAt = DateTimeOffset.UtcNow,
            ModelVersion = "financial_health_v3"
        };

        _aiApiMock
            .Setup(x => x.GetFinancialHealthAsync(It.IsAny<Guid>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(ApiResponse<FinancialHealthResponseDto>.Ok(dto));
    }

    private void SetupAlertsSuccess(List<AnomalyAlertDto>? alerts = null)
    {
        var list = alerts ?? [
            new AnomalyAlertDto
            {
                Id = Guid.NewGuid(),
                AlertType = "unusual_amount",
                Severity = "High",
                Title = "Unusual ₹48,500 transaction",
                Description = "Transaction at 2 AM exceeds normal pattern",
                AnomalyScore = 0.95f,
                TransactionAmount = 48_500m,
                DetectedAt = DateTimeOffset.UtcNow,
                Status = "Active"
            },
            new AnomalyAlertDto
            {
                Id = Guid.NewGuid(),
                AlertType = "frequency",
                Severity = "Medium",
                Title = "Frequent transactions",
                Description = "24 transactions in 1 day",
                AnomalyScore = 0.72f,
                DetectedAt = DateTimeOffset.UtcNow.AddDays(-1),
                Status = "Active"
            }
        ];

        _aiApiMock
            .Setup(x => x.GetAnomalyAlertsAsync(It.IsAny<Guid>(), It.IsAny<string?>(), It.IsAny<int>(), It.IsAny<int>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(ApiResponse<List<AnomalyAlertDto>>.Ok(list));
    }

    // ── Tests ─────────────────────────────────────────────────────────────

    [Fact]
    public void FinancialInsights_OnInit_CallsBorrowerProfileAndHealth()
    {
        SetupHealthSuccess();
        SetupAlertsSuccess();
        _ctx.RenderComponent<FinancialInsights>();

        _borrowerApiMock.Verify(x => x.GetProfileAsync(It.IsAny<CancellationToken>()), Times.Once);
        _aiApiMock.Verify(x => x.GetFinancialHealthAsync(TestBorrowerId, It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public void FinancialInsights_OnSuccess_ShowsHealthScore()
    {
        SetupHealthSuccess();
        SetupAlertsSuccess();
        var cut = _ctx.RenderComponent<FinancialInsights>();

        cut.Markup.Should().Contain("62");
    }

    [Fact]
    public void FinancialInsights_OnSuccess_ShowsRecommendations()
    {
        SetupHealthSuccess();
        SetupAlertsSuccess();
        var cut = _ctx.RenderComponent<FinancialInsights>();

        cut.Markup.Should().Contain("Aim for 20% savings rate");
    }

    [Fact]
    public void FinancialInsights_OnSuccess_ShowsAnomalyAlerts()
    {
        SetupHealthSuccess();
        SetupAlertsSuccess();
        var cut = _ctx.RenderComponent<FinancialInsights>();

        cut.Markup.Should().Contain("Unusual");
        cut.Markup.Should().Contain("Frequent transactions");
    }

    [Fact]
    public void FinancialInsights_NoAlerts_ShowsCleanMessage()
    {
        SetupHealthSuccess();
        SetupAlertsSuccess([]);
        var cut = _ctx.RenderComponent<FinancialInsights>();

        cut.Markup.Should().Contain("No anomalies detected");
    }

    [Fact]
    public void FinancialInsights_OnBorrowerProfileFailure_ShowsError()
    {
        _borrowerApiMock
            .Setup(x => x.GetProfileAsync(It.IsAny<CancellationToken>()))
            .ReturnsAsync(ApiResponse<BorrowerProfileDto>.Fail("Not found"));

        var cut = _ctx.RenderComponent<FinancialInsights>();

        cut.Markup.Should().Contain("Please complete your borrower profile");
    }

    [Fact]
    public void FinancialInsights_OnException_ShowsErrorMessage()
    {
        _borrowerApiMock
            .Setup(x => x.GetProfileAsync(It.IsAny<CancellationToken>()))
            .ThrowsAsync(new InvalidOperationException("Timeout"));

        var cut = _ctx.RenderComponent<FinancialInsights>();

        cut.Markup.Should().Contain("Timeout");
    }

    // ── Computed Properties ───────────────────────────────────────────────

    [Theory]
    [InlineData(70, Color.Success)]
    [InlineData(50, Color.Warning)]
    [InlineData(30, Color.Error)]
    public void GetHealthColor_ReturnsExpected(int score, Color expected)
    {
        var method = typeof(FinancialInsights).GetMethod(
            "GetHealthColor",
            System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.Public);
        method.Should().NotBeNull();
        var actual = (Color)method!.Invoke(null, [score])!;
        actual.Should().Be(expected);
    }

    [Theory]
    [InlineData(70, "Healthy")]
    [InlineData(50, "At Risk")]
    [InlineData(30, "Critical")]
    public void GetHealthCategory_ReturnsExpected(int score, string expected)
    {
        var method = typeof(FinancialInsights).GetMethod(
            "GetHealthCategory",
            System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.Public);
        method.Should().NotBeNull();
        var actual = (string)method!.Invoke(null, [score])!;
        actual.Should().Be(expected);
    }

    [Theory]
    [InlineData("High", Color.Error)]
    [InlineData("Medium", Color.Warning)]
    [InlineData("Low", Color.Info)]
    [InlineData("Other", Color.Default)]
    public void GetSeverityColor_ReturnsExpected(string severity, Color expected)
    {
        var method = typeof(FinancialInsights).GetMethod(
            "GetSeverityColor",
            System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.Public);
        method.Should().NotBeNull();
        var actual = (Color)method!.Invoke(null, [severity])!;
        actual.Should().Be(expected);
    }

    [Theory]
    [InlineData("High")]
    [InlineData("Medium")]
    [InlineData("Low")]
    public void GetSeverityIcon_ReturnsNonEmptyString(string severity)
    {
        var method = typeof(FinancialInsights).GetMethod(
            "GetSeverityIcon",
            System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.Public);
        method.Should().NotBeNull();
        var actual = (string)method!.Invoke(null, [severity])!;
        actual.Should().NotBeNullOrWhiteSpace();
    }
}
