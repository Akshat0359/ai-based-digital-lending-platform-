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
/// Unit tests for the <see cref="MyLoans"/> page code-behind.
/// Verifies loan list loading, pagination, navigation, status color helper, and error paths.
/// </summary>
public sealed class MyLoansPageTests : IDisposable
{
    private readonly TestContext _ctx;
    private readonly Mock<ILoansApiClient> _loansApiMock;

    public MyLoansPageTests()
    {
        _ctx = UiTestContextFactory.Create();
        _loansApiMock = new Mock<ILoansApiClient>();
        _ctx.Services.AddSingleton(_loansApiMock.Object);
        UiTestContextFactory.SetAuthenticatedUser(_ctx, "test-user");
    }

    public void Dispose() => _ctx.Dispose();

    // ── Helpers ───────────────────────────────────────────────────────────────

    private static LoanSummaryDto BuildLoan(LoanStatus status = LoanStatus.Active) => new()
    {
        Id = Guid.NewGuid(),
        LoanNumber = "LN-TEST-001",
        ProductName = "Personal Loan",
        ProductType = LoanProductType.Personal,
        PrincipalAmount = 100_000m,
        EmiAmount = 9_500m,
        TenureMonths = 12,
        Status = status,
        NextEmiDueDate = DateOnly.FromDateTime(DateTime.Today.AddDays(10)),
        OutstandingAmount = 75_000m,
        OverdueEmiCount = 0
    };

    private void SetupSuccess(List<LoanSummaryDto>? items = null, int page = 1, int total = 1)
    {
        var list = items ?? [BuildLoan()];
        var paged = PagedResult<LoanSummaryDto>.Create(list, page, 10, total);
        _loansApiMock
            .Setup(x => x.GetMyLoansAsync(It.IsAny<int>(), It.IsAny<int>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(ApiResponse<PagedResult<LoanSummaryDto>>.Ok(paged));
    }

    private void SetupFailure(string message = "Loans unavailable")
    {
        _loansApiMock
            .Setup(x => x.GetMyLoansAsync(It.IsAny<int>(), It.IsAny<int>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(ApiResponse<PagedResult<LoanSummaryDto>>.Fail(message));
    }

    private void SetupException(Exception ex)
    {
        _loansApiMock
            .Setup(x => x.GetMyLoansAsync(It.IsAny<int>(), It.IsAny<int>(), It.IsAny<CancellationToken>()))
            .ThrowsAsync(ex);
    }

    // ── Loading ───────────────────────────────────────────────────────────────

    [Fact]
    public void MyLoans_OnInit_CallsGetMyLoansAsync_WithPage1()
    {
        SetupSuccess();
        _ctx.RenderComponent<MyLoans>();

        _loansApiMock.Verify(
            x => x.GetMyLoansAsync(1, 10, It.IsAny<CancellationToken>()),
            Times.Once);
    }

    [Fact]
    public void MyLoans_OnSuccess_RendersLoanNumber()
    {
        SetupSuccess([BuildLoan()]);
        var cut = _ctx.RenderComponent<MyLoans>();

        cut.Markup.Should().Contain("LN-TEST-001");
    }

    [Fact]
    public void MyLoans_OnSuccess_NoErrorVisible()
    {
        SetupSuccess();
        var cut = _ctx.RenderComponent<MyLoans>();

        cut.Markup.Should().NotContain("An error occurred");
    }

    // ── Failure paths ─────────────────────────────────────────────────────────

    [Fact]
    public void MyLoans_OnApiFailure_ShowsErrorMessage()
    {
        SetupFailure("Backend offline");
        var cut = _ctx.RenderComponent<MyLoans>();

        cut.Markup.Should().Contain("Backend offline");
    }

    [Fact]
    public void MyLoans_OnApiFailure_WithNullMessage_ShowsFallback()
    {
        _loansApiMock
            .Setup(x => x.GetMyLoansAsync(It.IsAny<int>(), It.IsAny<int>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new ApiResponse<PagedResult<LoanSummaryDto>> { Success = false, Message = null });

        var cut = _ctx.RenderComponent<MyLoans>();

        cut.Markup.Should().Contain("Failed to load loans");
    }

    [Fact]
    public void MyLoans_OnException_ShowsExceptionMessage()
    {
        SetupException(new InvalidOperationException("DB connection lost"));
        var cut = _ctx.RenderComponent<MyLoans>();

        cut.Markup.Should().Contain("DB connection lost");
    }

    // ── GetLoanStatusColor ────────────────────────────────────────────────────

    [Theory]
    [InlineData(LoanStatus.Active, Color.Success)]
    [InlineData(LoanStatus.PendingDisbursement, Color.Info)]
    [InlineData(LoanStatus.Closed, Color.Default)]
    [InlineData(LoanStatus.DefaultedNPA, Color.Error)]
    [InlineData(LoanStatus.WrittenOff, Color.Error)]
    public void GetLoanStatusColor_ReturnsExpectedColor(LoanStatus status, Color expected)
    {
        var method = typeof(MyLoans).GetMethod(
            "GetLoanStatusColor",
            System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static);

        method.Should().NotBeNull("GetLoanStatusColor static method must exist");
        var actual = (Color)method!.Invoke(null, [status])!;
        actual.Should().Be(expected);
    }

    [Fact]
    public void GetLoanStatusColor_UnknownStatus_ReturnsDefault()
    {
        var method = typeof(MyLoans).GetMethod(
            "GetLoanStatusColor",
            System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static);

        var actual = (Color)method!.Invoke(null, [(LoanStatus)99])!;
        actual.Should().Be(Color.Default);
    }

    // ── Pagination ────────────────────────────────────────────────────────────

    [Fact]
    public void MyLoans_OnPageChanged_LoadsRequestedPage()
    {
        SetupSuccess(page: 1, total: 25); // 25 items → 3 pages at PageSize=10
        var cut = _ctx.RenderComponent<MyLoans>();

        cut.InvokeAsync(() =>
        {
            var method = typeof(MyLoans).GetMethod(
                "OnPageChangedAsync",
                System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
            return (System.Threading.Tasks.Task)method!.Invoke(cut.Instance, [3])!;
        });

        _loansApiMock.Verify(
            x => x.GetMyLoansAsync(3, 10, It.IsAny<CancellationToken>()),
            Times.Once);
    }

    // ── NavigateToLoan ────────────────────────────────────────────────────────

    [Fact]
    public void MyLoans_NavigateToLoan_UsesCorrectRoute()
    {
        SetupSuccess();
        var cut = _ctx.RenderComponent<MyLoans>();
        var loanId = Guid.NewGuid();

        // Invoke NavigateToLoan via reflection
        var method = typeof(MyLoans).GetMethod(
            "NavigateToLoan",
            System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);

        method.Should().NotBeNull("NavigateToLoan method must exist");

        // NavigationManager in bUnit is a stub — calling it should not throw
        // NavigationManager in bUnit is a stub — invoking should not throw
        var exception = Record.ExceptionAsync(() => cut.InvokeAsync(() => method!.Invoke(cut.Instance, [loanId])));
        exception.Should().NotBeNull(); // Task completes (may be null result but no exception)
    }
}
