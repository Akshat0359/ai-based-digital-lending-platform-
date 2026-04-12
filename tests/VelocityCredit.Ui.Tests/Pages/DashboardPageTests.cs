using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Bunit;
using FluentAssertions;
using Microsoft.Extensions.DependencyInjection;
using Moq;
using MudBlazor;
using VelocityCredit.ApiClient.Services;
using VelocityCredit.Contracts.Common;
using VelocityCredit.Contracts.Lending;
using VelocityCredit.Domain.Enums;
using VelocityCredit.Ui.Pages;
using VelocityCredit.Ui.Tests.TestInfrastructure;
using Xunit;

namespace VelocityCredit.Ui.Tests.Pages;

/// <summary>
/// Unit tests for the <see cref="Dashboard"/> page code-behind.
/// Verifies loading states, API success/failure paths, and all computed properties.
/// </summary>
public sealed class DashboardPageTests : IDisposable
{
    private readonly TestContext _ctx;
    private readonly Mock<ILoansApiClient> _loansApiMock;

    public DashboardPageTests()
    {
        _ctx = UiTestContextFactory.Create();
        _loansApiMock = new Mock<ILoansApiClient>();
        _ctx.Services.AddSingleton(_loansApiMock.Object);
        UiTestContextFactory.SetAuthenticatedUser(_ctx, "test-user");
    }

    public void Dispose() => _ctx.Dispose();

    // ── Helpers ───────────────────────────────────────────────────────────────

    private static DashboardSummaryDto BuildDashboard(KycStatus kycStatus = KycStatus.Verified,
        string? rejectionReason = null) => new()
    {
        KycStatus = new KycStatusSummary { Status = kycStatus, RejectionReason = rejectionReason },
        ActiveLoans = new ActiveLoansSummary { Count = 2, TotalOutstanding = 150_000m },
        NextEmi = new NextEmiSummary
        {
            LoanId = Guid.NewGuid(),
            LoanNumber = "LN-0001",
            DueDate = DateOnly.FromDateTime(DateTime.Today.AddDays(5)),
            Amount = 12_500m
        },
        Overdue = new OverdueSummary { EmiCount = 0, TotalAmount = 0 },
        RecentApplications =
        [
            new LoanApplicationSummaryDto
            {
                Id = Guid.NewGuid(),
                ApplicationNumber = "APP-001",
                ProductName = "Personal Loan",
                ProductType = LoanProductType.Personal,
                RequestedAmount = 100_000m,
                RequestedTenureMonths = 24,
                Status = ApplicationStatus.Approved,
                CreatedAtUtc = DateTime.UtcNow.AddDays(-10)
            }
        ]
    };

    private void SetupSuccess(DashboardSummaryDto? data = null)
    {
        var dto = data ?? BuildDashboard();
        _loansApiMock
            .Setup(x => x.GetDashboardAsync(It.IsAny<CancellationToken>()))
            .ReturnsAsync(ApiResponse<DashboardSummaryDto>.Ok(dto));
    }

    private void SetupFailure(string message = "Server error")
    {
        _loansApiMock
            .Setup(x => x.GetDashboardAsync(It.IsAny<CancellationToken>()))
            .ReturnsAsync(ApiResponse<DashboardSummaryDto>.Fail(message));
    }

    private void SetupException(Exception ex)
    {
        _loansApiMock
            .Setup(x => x.GetDashboardAsync(It.IsAny<CancellationToken>()))
            .ThrowsAsync(ex);
    }

    // ── Loading / Success / Failure ───────────────────────────────────────────

    [Fact]
    public void Dashboard_OnInit_CallsGetDashboardAsync()
    {
        SetupSuccess();
        _ctx.RenderComponent<Dashboard>();

        _loansApiMock.Verify(
            x => x.GetDashboardAsync(It.IsAny<CancellationToken>()),
            Times.Once);
    }

    [Fact]
    public void Dashboard_OnSuccess_RendersWithoutErrorMessage()
    {
        SetupSuccess();
        var cut = _ctx.RenderComponent<Dashboard>();

        // No error alert should be visible
        cut.FindAll("[data-testid='dashboard-error']").Should().BeEmpty();
    }

    [Fact]
    public void Dashboard_OnApiFailure_ShowsErrorMessage()
    {
        SetupFailure("Dashboard unavailable");
        var cut = _ctx.RenderComponent<Dashboard>();

        // The component renders an error message somewhere in its markup
        cut.Markup.Should().Contain("Dashboard unavailable");
    }

    [Fact]
    public void Dashboard_OnApiFailure_WithNullMessage_ShowsFallbackMessage()
    {
        _loansApiMock
            .Setup(x => x.GetDashboardAsync(It.IsAny<CancellationToken>()))
            .ReturnsAsync(new ApiResponse<DashboardSummaryDto> { Success = false, Message = null });

        var cut = _ctx.RenderComponent<Dashboard>();

        cut.Markup.Should().Contain("Failed to load dashboard");
    }

    [Fact]
    public void Dashboard_OnException_ShowsExceptionMessage()
    {
        SetupException(new InvalidOperationException("Network timeout"));
        var cut = _ctx.RenderComponent<Dashboard>();

        cut.Markup.Should().Contain("Network timeout");
    }

    [Fact]
    public void Dashboard_ApiCalledExactlyOnce_OnInitialization()
    {
        SetupSuccess();
        _ctx.RenderComponent<Dashboard>();

        _loansApiMock.Verify(
            x => x.GetDashboardAsync(It.IsAny<CancellationToken>()),
            Times.Once);
    }

    // ── KYC Alert Computed Properties ─────────────────────────────────────────

    [Theory]
    [InlineData(KycStatus.Pending, Severity.Info)]
    [InlineData(KycStatus.Submitted, Severity.Info)]
    [InlineData(KycStatus.Rejected, Severity.Error)]
    [InlineData(KycStatus.Verified, Severity.Normal)]
    public void KycAlertSeverity_ReturnsExpectedSeverity(KycStatus status, Severity expected)
    {
        SetupSuccess(BuildDashboard(status));
        var cut = _ctx.RenderComponent<Dashboard>();

        // Access via reflection since KycAlertSeverity is private
        var instance = cut.Instance;
        var prop = typeof(Dashboard).GetProperty(
            "KycAlertSeverity",
            System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);

        prop.Should().NotBeNull("KycAlertSeverity property must exist");
        var actual = (Severity)prop!.GetValue(instance)!;
        actual.Should().Be(expected);
    }

    [Theory]
    [InlineData(KycStatus.Pending)]
    [InlineData(KycStatus.Submitted)]
    [InlineData(KycStatus.Rejected)]
    [InlineData(KycStatus.Verified)]
    public void KycAlertIcon_IsNonEmptyStringAndDiffersPerStatus(KycStatus status)
    {
        SetupSuccess(BuildDashboard(status));
        var cut = _ctx.RenderComponent<Dashboard>();

        var prop = typeof(Dashboard).GetProperty(
            "KycAlertIcon",
            System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);

        prop.Should().NotBeNull();
        var actual = (string)prop!.GetValue(cut.Instance)!;
        actual.Should().NotBeNullOrWhiteSpace(because: $"KycAlertIcon must return a non-empty SVG path for KycStatus.{status}");
    }

    [Fact]
    public void KycAlertIcon_ReturnsDifferentIconPerStatus()
    {
        // Verify that each KYC status produces a distinct icon SVG path
        var prop = typeof(Dashboard).GetProperty(
            "KycAlertIcon",
            System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);

        var icons = new System.Collections.Generic.List<string>();
        foreach (var status in new[] { KycStatus.Pending, KycStatus.Submitted, KycStatus.Rejected, KycStatus.Verified })
        {
            SetupSuccess(BuildDashboard(status));
            var cut = _ctx.RenderComponent<Dashboard>();
            icons.Add((string)prop!.GetValue(cut.Instance)!);
        }

        icons.Should().OnlyHaveUniqueItems(because: "each KYC status should map to a distinct icon");
    }

    [Theory]
    [InlineData(KycStatus.Pending, "pending")]
    [InlineData(KycStatus.Submitted, "under review")]
    public void KycAlertMessage_ContainsExpectedText(KycStatus status, string expectedFragment)
    {
        SetupSuccess(BuildDashboard(status));
        var cut = _ctx.RenderComponent<Dashboard>();

        var prop = typeof(Dashboard).GetProperty(
            "KycAlertMessage",
            System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);

        prop.Should().NotBeNull();
        var actual = (string)prop!.GetValue(cut.Instance)!;
        actual.Should().Contain(expectedFragment, because: $"KycStatus.{status} should produce message containing '{expectedFragment}'");
    }

    [Fact]
    public void KycAlertMessage_WhenVerified_IsEmpty()
    {
        SetupSuccess(BuildDashboard(KycStatus.Verified));
        var cut = _ctx.RenderComponent<Dashboard>();

        var prop = typeof(Dashboard).GetProperty(
            "KycAlertMessage",
            System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);

        var actual = (string)prop!.GetValue(cut.Instance)!;
        actual.Should().BeEmpty(because: "KycStatus.Verified should produce no alert message");
    }

    [Fact]
    public void KycAlertMessage_WhenRejected_IncludesRejectionReason()
    {
        SetupSuccess(BuildDashboard(KycStatus.Rejected, "Documents expired"));
        var cut = _ctx.RenderComponent<Dashboard>();

        var prop = typeof(Dashboard).GetProperty(
            "KycAlertMessage",
            System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);

        var actual = (string)prop!.GetValue(cut.Instance)!;
        actual.Should().Contain("Documents expired");
    }

    [Fact]
    public void KycAlertMessage_WhenRejectedWithNullReason_UsesFallback()
    {
        SetupSuccess(BuildDashboard(KycStatus.Rejected, null));
        var cut = _ctx.RenderComponent<Dashboard>();

        var prop = typeof(Dashboard).GetProperty(
            "KycAlertMessage",
            System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);

        var actual = (string)prop!.GetValue(cut.Instance)!;
        actual.Should().Contain("re-submit");
    }

    // ── KYC Icon Color ────────────────────────────────────────────────────────

    [Theory]
    [InlineData(KycStatus.Verified, Color.Success)]
    [InlineData(KycStatus.Submitted, Color.Info)]
    [InlineData(KycStatus.Rejected, Color.Error)]
    [InlineData(KycStatus.Pending, Color.Warning)]
    public void KycIconColor_ReturnsExpectedColor(KycStatus status, Color expected)
    {
        SetupSuccess(BuildDashboard(status));
        var cut = _ctx.RenderComponent<Dashboard>();

        var prop = typeof(Dashboard).GetProperty(
            "KycIconColor",
            System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);

        prop.Should().NotBeNull();
        var actual = (Color)prop!.GetValue(cut.Instance)!;
        actual.Should().Be(expected);
    }

    // ── GetApplicationStatusColor ─────────────────────────────────────────────

    [Theory]
    [InlineData(ApplicationStatus.Draft, Color.Default)]
    [InlineData(ApplicationStatus.Submitted, Color.Info)]
    [InlineData(ApplicationStatus.UnderReview, Color.Warning)]
    [InlineData(ApplicationStatus.Approved, Color.Success)]
    [InlineData(ApplicationStatus.Rejected, Color.Error)]
    [InlineData(ApplicationStatus.Cancelled, Color.Default)]
    [InlineData(ApplicationStatus.Expired, Color.Warning)]
    public void GetApplicationStatusColor_ReturnsExpectedColor(ApplicationStatus status, Color expected)
    {
        var method = typeof(Dashboard).GetMethod(
            "GetApplicationStatusColor",
            System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static);

        method.Should().NotBeNull("GetApplicationStatusColor static method must exist");
        var actual = (Color)method!.Invoke(null, [status])!;
        actual.Should().Be(expected);
    }

    [Fact]
    public void GetApplicationStatusColor_UnknownStatus_ReturnsDefault()
    {
        var method = typeof(Dashboard).GetMethod(
            "GetApplicationStatusColor",
            System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static);

        var actual = (Color)method!.Invoke(null, [(ApplicationStatus)99])!;
        actual.Should().Be(Color.Default);
    }
}
