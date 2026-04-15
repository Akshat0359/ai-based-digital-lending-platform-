using System;
using System.Collections.Generic;
using System.Threading;
using Bunit;
using FluentAssertions;
using Microsoft.Extensions.DependencyInjection;
using Moq;
using MudBlazor;
using VelocityCredit.Contracts.Admin;
using VelocityCredit.Contracts.Common;
using VelocityCredit.Ui.Pages;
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

    public AdminAiDashboardPageTests()
    {
        _ctx = UiTestContextFactory.Create();
        UiTestContextFactory.SetAuthenticatedUser(_ctx, "admin-user");

        // MudSelect requires MudPopoverProvider in the render tree
        _ctx.RenderComponent<MudPopoverProvider>();
    }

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
