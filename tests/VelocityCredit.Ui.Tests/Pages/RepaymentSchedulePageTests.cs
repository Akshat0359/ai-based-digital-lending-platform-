using System;
using System.Collections.Generic;
using System.Threading;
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
/// Unit tests for the <see cref="RepaymentSchedule"/> page code-behind.
/// Verifies schedule loading, installment ordering, row styling, status color, and error paths.
/// </summary>
public sealed class RepaymentSchedulePageTests : IDisposable
{
    private readonly TestContext _ctx;
    private readonly Mock<ILoansApiClient> _loansApiMock;

    public RepaymentSchedulePageTests()
    {
        _ctx = UiTestContextFactory.Create();
        _loansApiMock = new Mock<ILoansApiClient>();
        _ctx.Services.AddSingleton(_loansApiMock.Object);
        UiTestContextFactory.SetAuthenticatedUser(_ctx, "test-user");
    }

    public void Dispose() => _ctx.Dispose();

    // ── Helpers ───────────────────────────────────────────────────────────────

    private static EmiDto BuildEmi(int installmentNumber, EmiStatus status = EmiStatus.Upcoming) => new()
    {
        Id = Guid.NewGuid(),
        InstallmentNumber = installmentNumber,
        DueDate = DateOnly.FromDateTime(DateTime.Today.AddMonths(installmentNumber)),
        TotalAmount = 15_400m,
        PrincipalComponent = 12_000m,
        InterestComponent = 3_400m,
        RemainingBalance = 200_000m - (installmentNumber * 12_000m),
        Status = status,
        LateFee = 0m
    };

    private void SetupSuccess(List<EmiDto>? emis = null)
    {
        var list = emis ?? [BuildEmi(1), BuildEmi(2), BuildEmi(3)];
        _loansApiMock
            .Setup(x => x.GetRepaymentScheduleAsync(It.IsAny<Guid>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(ApiResponse<List<EmiDto>>.Ok(list));
    }

    private void SetupFailure(string message = "Schedule unavailable")
    {
        _loansApiMock
            .Setup(x => x.GetRepaymentScheduleAsync(It.IsAny<Guid>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(ApiResponse<List<EmiDto>>.Fail(message));
    }

    private void SetupException(Exception ex)
    {
        _loansApiMock
            .Setup(x => x.GetRepaymentScheduleAsync(It.IsAny<Guid>(), It.IsAny<CancellationToken>()))
            .ThrowsAsync(ex);
    }

    // ── Loading ───────────────────────────────────────────────────────────────

    [Fact]
    public void RepaymentSchedule_OnInit_CallsGetRepaymentScheduleAsync()
    {
        var loanId = Guid.NewGuid();
        SetupSuccess();

        _ctx.RenderComponent<RepaymentSchedule>(p => p.Add(x => x.LoanId, loanId));

        _loansApiMock.Verify(
            x => x.GetRepaymentScheduleAsync(loanId, It.IsAny<CancellationToken>()),
            Times.Once);
    }

    [Fact]
    public void RepaymentSchedule_OnSuccess_NoErrorVisible()
    {
        SetupSuccess();
        var cut = _ctx.RenderComponent<RepaymentSchedule>(p => p.Add(x => x.LoanId, Guid.NewGuid()));

        cut.Markup.Should().NotContain("An error occurred");
    }

    // ── Ordering ──────────────────────────────────────────────────────────────

    [Fact]
    public void RepaymentSchedule_OnSuccess_SortsEmisByInstallmentNumber()
    {
        // Provide out-of-order EMIs — the component should sort them
        var emis = new List<EmiDto>
        {
            BuildEmi(3, EmiStatus.Upcoming),
            BuildEmi(1, EmiStatus.Paid),
            BuildEmi(2, EmiStatus.Due)
        };

        SetupSuccess(emis);
        var cut = _ctx.RenderComponent<RepaymentSchedule>(p => p.Add(x => x.LoanId, Guid.NewGuid()));

        // Access the schedule field via reflection
        var field = typeof(RepaymentSchedule).GetField(
            "schedule",
            System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);

        field.Should().NotBeNull("schedule field must exist");
        var schedule = (List<EmiDto>)field!.GetValue(cut.Instance)!;

        schedule.Should().BeInAscendingOrder(e => e.InstallmentNumber,
            because: "EMIs must be ordered by installment number ascending");
    }

    // ── Failure paths ─────────────────────────────────────────────────────────

    [Fact]
    public void RepaymentSchedule_OnApiFailure_ShowsErrorMessage()
    {
        SetupFailure("Loan not found");
        var cut = _ctx.RenderComponent<RepaymentSchedule>(p => p.Add(x => x.LoanId, Guid.NewGuid()));

        cut.Markup.Should().Contain("Loan not found");
    }

    [Fact]
    public void RepaymentSchedule_OnApiFailure_WithNullMessage_ShowsFallback()
    {
        _loansApiMock
            .Setup(x => x.GetRepaymentScheduleAsync(It.IsAny<Guid>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new ApiResponse<List<EmiDto>> { Success = false, Message = null });

        var cut = _ctx.RenderComponent<RepaymentSchedule>(p => p.Add(x => x.LoanId, Guid.NewGuid()));

        cut.Markup.Should().Contain("Failed to load repayment schedule");
    }

    [Fact]
    public void RepaymentSchedule_OnException_ShowsExceptionMessage()
    {
        SetupException(new HttpRequestException("Gateway timeout"));
        var cut = _ctx.RenderComponent<RepaymentSchedule>(p => p.Add(x => x.LoanId, Guid.NewGuid()));

        cut.Markup.Should().Contain("Gateway timeout");
    }

    // ── RowStyle ──────────────────────────────────────────────────────────────

    [Theory]
    [InlineData(EmiStatus.Overdue, "rgba(244, 67, 54")]
    [InlineData(EmiStatus.Paid, "rgba(76, 175, 80")]
    [InlineData(EmiStatus.Due, "rgba(255, 152, 0")]
    [InlineData(EmiStatus.Upcoming, "")]
    public void RowStyle_ReturnsExpectedStyleFragment(EmiStatus status, string expectedFragment)
    {
        var method = typeof(RepaymentSchedule).GetMethod(
            "RowStyle",
            System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static);

        method.Should().NotBeNull("RowStyle static method must exist");
        var emi = BuildEmi(1, status);
        var actual = (string)method!.Invoke(null, [emi, 0])!;

        if (string.IsNullOrEmpty(expectedFragment))
            actual.Should().BeEmpty(because: $"EmiStatus.{status} should produce no background style");
        else
            actual.Should().Contain(expectedFragment, because: $"EmiStatus.{status} should use color '{expectedFragment}'");
    }

    // ── GetEmiStatusColor ─────────────────────────────────────────────────────

    [Theory]
    [InlineData(EmiStatus.Upcoming, Color.Info)]
    [InlineData(EmiStatus.Due, Color.Warning)]
    [InlineData(EmiStatus.Overdue, Color.Error)]
    [InlineData(EmiStatus.Paid, Color.Success)]
    [InlineData(EmiStatus.PartiallyPaid, Color.Warning)]
    [InlineData(EmiStatus.Waived, Color.Default)]
    public void GetEmiStatusColor_ReturnsExpectedColor(EmiStatus status, Color expected)
    {
        var method = typeof(RepaymentSchedule).GetMethod(
            "GetEmiStatusColor",
            System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static);

        method.Should().NotBeNull();
        var actual = (Color)method!.Invoke(null, [status])!;
        actual.Should().Be(expected);
    }

    [Fact]
    public void GetEmiStatusColor_UnknownStatus_ReturnsDefault()
    {
        var method = typeof(RepaymentSchedule).GetMethod(
            "GetEmiStatusColor",
            System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static);

        var actual = (Color)method!.Invoke(null, [(EmiStatus)99])!;
        actual.Should().Be(Color.Default);
    }

    // ── Breadcrumbs ───────────────────────────────────────────────────────────

    [Fact]
    public void RepaymentSchedule_OnInit_BreadcrumbsContainMyLoansAndSchedule()
    {
        SetupSuccess();
        var cut = _ctx.RenderComponent<RepaymentSchedule>(p => p.Add(x => x.LoanId, Guid.NewGuid()));

        cut.Markup.Should().Contain("My Loans");
        cut.Markup.Should().Contain("Schedule");
    }
}
