using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Bunit;
using FluentAssertions;
using Microsoft.Extensions.DependencyInjection;
using Moq;
using MudBlazor;
using VelocityCredit.AdminApiClient.Services;
using VelocityCredit.AdminUi.Pages;
using VelocityCredit.Contracts.AI;
using VelocityCredit.Contracts.Admin;
using VelocityCredit.Contracts.Common;
using VelocityCredit.Ui.Tests.TestInfrastructure;
using Xunit;

namespace VelocityCredit.Ui.Tests.Pages;

/// <summary>
/// Unit tests for the <see cref="AdminAiDashboard"/> page (Phase 5 enhanced).
/// Verifies loading states, dashboard rendering, and computed properties.
/// </summary>
public sealed class AdminAiDashboardPageTests : IDisposable
{
    private readonly TestContext _ctx;
    private readonly Mock<IAdminAiApiClient> _aiClient;

    public AdminAiDashboardPageTests()
    {
        _ctx = UiTestContextFactory.Create();

        _aiClient = new Mock<IAdminAiApiClient>(MockBehavior.Strict);
        _aiClient
            .Setup(c => c.GetDashboardAsync(It.IsAny<CancellationToken>()))
            .ReturnsAsync(BuildDashboardResponse());
        _ctx.Services.AddSingleton(_aiClient.Object);

        UiTestContextFactory.SetAuthenticatedUser(_ctx, "admin-user");

        // MudSelect requires MudPopoverProvider in the render tree. Register services
        // before this first RenderComponent call, otherwise the service provider locks.
        _ctx.RenderComponent<MudPopoverProvider>();
    }

    private static ApiResponse<AiDashboardResponseDto> BuildDashboardResponse()
    {
        var dto = new AiDashboardResponseDto
        {
            Models =
            [
                BuildModelStatus("credit_scoring", "v1"),
                BuildModelStatus("loan_recommendation", "v1"),
                BuildModelStatus("anomaly_detection", "v1"),
                BuildModelStatus("financial_health", "v3"),
            ],
            ChatbotUsage = new ChatbotUsageDto(),
            RecentAlerts = new AlertSummaryDto
            {
                TotalActiveAlerts = 3,
                HighSeverity = 1,
                MediumSeverity = 1,
                LowSeverity = 1,
            },
        };
        return ApiResponse<AiDashboardResponseDto>.Ok(dto, "ok");
    }

    private static ModelStatusDto BuildModelStatus(string name, string version) => new()
    {
        Name = name,
        Version = version,
        Status = "Active",
        TotalPredictions = 0,
        AverageInferenceMs = 0,
        ReportedMetrics = new Dictionary<string, double>
        {
            ["auc"] = 0.88,
            ["precision"] = 0.82,
            ["recall"] = 0.79,
            ["f1"] = 0.80,
            ["threshold"] = 0.5,
        },
    };

    public void Dispose() => _ctx.Dispose();

    // ── Tests ─────────────────────────────────────────────────────────────

    [Fact]
    public void AdminAiDashboard_OnInit_RendersWithoutError()
    {
        var cut = _ctx.RenderComponent<AdminAiDashboard>();

        cut.Markup.Should().Contain("AI Model Dashboard");
    }

    [Fact]
    public void AdminAiDashboard_Shows_ModelCards()
    {
        var cut = _ctx.RenderComponent<AdminAiDashboard>();

        cut.Markup.Should().Contain("Credit Scoring");
        cut.Markup.Should().Contain("Loan Recommendation");
        cut.Markup.Should().Contain("Anomaly Detection");
        cut.Markup.Should().Contain("Financial Health");
    }

    [Fact]
    public void AdminAiDashboard_Shows_DetailedMetricsSection()
    {
        var cut = _ctx.RenderComponent<AdminAiDashboard>();

        cut.Markup.Should().Contain("Detailed Metrics");
    }

    [Fact]
    public void AdminAiDashboard_Shows_AlertsSection()
    {
        var cut = _ctx.RenderComponent<AdminAiDashboard>();

        cut.Markup.Should().Contain("Alerts");
        cut.Markup.Should().Contain("Acknowledge");
    }

    [Fact]
    public void AdminAiDashboard_Shows_PredictionVolumeSummary()
    {
        var cut = _ctx.RenderComponent<AdminAiDashboard>();

        cut.Markup.Should().Contain("PREDICTIONS (24H)");
        cut.Markup.Should().Contain("PREDICTIONS (7D)");
        cut.Markup.Should().Contain("PREDICTIONS (30D)");
    }

    [Fact]
    public void AdminAiDashboard_OnApiFailure_ShowsErrorMessage()
    {
        _aiClient
            .Setup(c => c.GetDashboardAsync(It.IsAny<CancellationToken>()))
            .ReturnsAsync(ApiResponse<AiDashboardResponseDto>.Fail("Service offline"));

        var cut = _ctx.RenderComponent<AdminAiDashboard>();

        cut.Markup.Should().Contain("Service offline");
    }

    [Fact]
    public void MapToDashboardView_PopulatesMetricsFromReportedMetricsDictionary()
    {
        var source = new AiDashboardResponseDto
        {
            Models =
            [
                new ModelStatusDto
                {
                    Name = "credit_scoring",
                    Version = "v1",
                    Status = "Active",
                    TotalPredictions = 1234,
                    ReportedMetrics = new Dictionary<string, double>
                    {
                        ["auc"] = 0.91,
                        ["precision"] = 0.88,
                        ["recall"] = 0.84,
                        ["f1"] = 0.86,
                        ["threshold"] = 0.4,
                    },
                },
            ],
            RecentAlerts = new AlertSummaryDto(),
        };

        var method = typeof(AdminAiDashboard).GetMethod(
            "MapToDashboardView",
            System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static
                | System.Reflection.BindingFlags.Public);
        method.Should().NotBeNull();
        var view = (AiDashboardDto)method!.Invoke(null, [source])!;

        view.Models.Should().HaveCount(1);
        var model = view.Models[0];
        model.ModelName.Should().Be("Credit Scoring");
        model.ModelVersion.Should().Be("v1");
        model.Status.Should().Be("Active");
        model.Auc.Should().BeApproximately(0.91m, 0.001m);
        model.Precision.Should().BeApproximately(0.88m, 0.001m);
        model.Recall.Should().BeApproximately(0.84m, 0.001m);
        model.F1Score.Should().BeApproximately(0.86m, 0.001m);
        model.Threshold.Should().BeApproximately(0.4m, 0.001m);
        model.PredictionsLast30d.Should().Be(1234);
        view.PredictionVolume.Last30Days.Should().Be(1234);
    }

    // ── Computed Properties ───────────────────────────────────────────────

    [Theory]
    [InlineData("Active", Color.Success)]
    [InlineData("OK", Color.Success)]
    [InlineData("Degraded", Color.Warning)]
    [InlineData("Offline", Color.Error)]
    [InlineData("Error", Color.Error)]
    [InlineData("Unknown", Color.Default)]
    public void GetStatusColor_ReturnsExpected(string status, Color expected)
    {
        var method = typeof(AdminAiDashboard).GetMethod(
            "GetStatusColor",
            System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.Public);
        method.Should().NotBeNull();
        var actual = (Color)method!.Invoke(null, [status])!;
        actual.Should().Be(expected);
    }

    [Theory]
    [InlineData("Active")]
    [InlineData("OK")]
    [InlineData("Degraded")]
    [InlineData("Offline")]
    [InlineData("Error")]
    public void GetStatusIcon_ReturnsNonEmptyString(string status)
    {
        var method = typeof(AdminAiDashboard).GetMethod(
            "GetStatusIcon",
            System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.Public);
        method.Should().NotBeNull();
        var actual = (string)method!.Invoke(null, [status])!;
        actual.Should().NotBeNullOrWhiteSpace();
    }

    [Theory]
    [InlineData(0.90, Color.Success)]
    [InlineData(0.85, Color.Success)]
    [InlineData(0.75, Color.Warning)]
    [InlineData(0.70, Color.Warning)]
    [InlineData(0.60, Color.Error)]
    public void GetAucColor_ReturnsExpected(double auc, Color expected)
    {
        var method = typeof(AdminAiDashboard).GetMethod(
            "GetAucColor",
            System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.Public);
        method.Should().NotBeNull();
        var actual = (Color)method!.Invoke(null, [(decimal)auc])!;
        actual.Should().Be(expected);
    }

    [Theory]
    [InlineData(AiAlertSeverity.Critical, Color.Error)]
    [InlineData(AiAlertSeverity.High, Color.Error)]
    [InlineData(AiAlertSeverity.Medium, Color.Warning)]
    [InlineData(AiAlertSeverity.Low, Color.Info)]
    public void GetAlertSeverityColor_ReturnsExpected(AiAlertSeverity severity, Color expected)
    {
        var method = typeof(AdminAiDashboard).GetMethod(
            "GetAlertSeverityColor",
            System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.Public);
        method.Should().NotBeNull();
        var actual = (Color)method!.Invoke(null, [severity])!;
        actual.Should().Be(expected);
    }
}
