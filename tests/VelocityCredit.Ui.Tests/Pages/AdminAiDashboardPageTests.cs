using System;
using System.Collections.Generic;
using System.Threading;
using Bunit;
using FluentAssertions;
using Microsoft.Extensions.DependencyInjection;
using Moq;
using MudBlazor;
using VelocityCredit.ApiClient.Services;
using VelocityCredit.Contracts.AI;
using VelocityCredit.Contracts.Common;
using VelocityCredit.Ui.Pages;
using VelocityCredit.Ui.Tests.TestInfrastructure;
using Xunit;

namespace VelocityCredit.Ui.Tests.Pages;

/// <summary>
/// Unit tests for the <see cref="AdminAiDashboard"/> page code-behind.
/// Verifies loading states, dashboard rendering, and computed properties.
/// </summary>
public sealed class AdminAiDashboardPageTests : IDisposable
{
    private readonly TestContext _ctx;
    private readonly Mock<IAiApiClient> _aiApiMock;

    public AdminAiDashboardPageTests()
    {
        _ctx = UiTestContextFactory.Create();
        _aiApiMock = new Mock<IAiApiClient>();
        _ctx.Services.AddSingleton(_aiApiMock.Object);
        UiTestContextFactory.SetAuthenticatedUser(_ctx, "admin-user");
    }

    public void Dispose() => _ctx.Dispose();

    // ── Tests ─────────────────────────────────────────────────────────────

    [Fact]
    public void AdminAiDashboard_OnInit_RendersWithoutError()
    {
        var cut = _ctx.RenderComponent<AdminAiDashboard>();

        // Should render the placeholder dashboard
        cut.Markup.Should().Contain("Admin AI Dashboard");
    }

    [Fact]
    public void AdminAiDashboard_Shows_SummaryCards()
    {
        var cut = _ctx.RenderComponent<AdminAiDashboard>();

        cut.Markup.Should().Contain("AI MODELS");
        cut.Markup.Should().Contain("CONVERSATIONS");
        cut.Markup.Should().Contain("MONTHLY COST");
        cut.Markup.Should().Contain("ALERTS");
    }

    [Fact]
    public void AdminAiDashboard_Shows_ModelPerformanceSection()
    {
        var cut = _ctx.RenderComponent<AdminAiDashboard>();

        cut.Markup.Should().Contain("Model Performance");
    }

    // ── Computed Properties ───────────────────────────────────────────────

    [Theory]
    [InlineData("Active", Color.Success)]
    [InlineData("OK", Color.Success)]
    [InlineData("Degraded", Color.Warning)]
    [InlineData("Offline", Color.Error)]
    [InlineData("Error", Color.Error)]
    [InlineData("Unknown", Color.Default)]
    public void GetModelStatusColor_ReturnsExpected(string status, Color expected)
    {
        var method = typeof(AdminAiDashboard).GetMethod(
            "GetModelStatusColor",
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
    public void GetModelStatusIcon_ReturnsNonEmptyString(string status)
    {
        var method = typeof(AdminAiDashboard).GetMethod(
            "GetModelStatusIcon",
            System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.Public);
        method.Should().NotBeNull();
        var actual = (string)method!.Invoke(null, [status])!;
        actual.Should().NotBeNullOrWhiteSpace();
    }
}
