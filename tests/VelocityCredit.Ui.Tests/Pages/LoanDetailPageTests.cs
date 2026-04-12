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
/// Unit tests for the <see cref="LoanDetail"/> page code-behind.
/// Verifies loan loading, breadcrumb updates, parameter change re-loading,
/// status/EMI color helpers, and progress percentage calculation.
/// </summary>
public sealed class LoanDetailPageTests : IDisposable
{
    private readonly TestContext _ctx;
    private readonly Mock<ILoansApiClient> _loansApiMock;

    public LoanDetailPageTests()
    {
        _ctx = UiTestContextFactory.Create();
        _loansApiMock = new Mock<ILoansApiClient>();
        _ctx.Services.AddSingleton(_loansApiMock.Object);
        UiTestContextFactory.SetAuthenticatedUser(_ctx, "test-user");
    }

    public void Dispose() => _ctx.Dispose();

    // ── Helpers ───────────────────────────────────────────────────────────────

    private static LoanDetailDto BuildLoan(
        Guid? id = null,
        LoanStatus status = LoanStatus.Active,
        int paidEmiCount = 6,
        int tenureMonths = 24) => new()
    {
        Id = id ?? Guid.NewGuid(),
        LoanNumber = "LN-2024-001",
        ApplicationId = Guid.NewGuid(),
        ApplicationNumber = "APP-001",
        BorrowerId = Guid.NewGuid(),
        BorrowerName = "Jane Doe",
        LoanProductId = Guid.NewGuid(),
        ProductName = "Personal Loan",
        PrincipalAmount = 200_000m,
        InterestRatePerAnnum = 14m,
        TenureMonths = tenureMonths,
        EmiAmount = 15_400m,
        TotalInterest = 169_600m,
        TotalPayable = 369_600m,
        ProcessingFee = 2_000m,
        Status = status,
        DisbursedAmount = 200_000m,
        DisbursedAt = DateTime.UtcNow.AddMonths(-6),
        OutstandingPrincipal = 150_000m,
        OutstandingAmount = 160_000m,
        NextEmiDueDate = DateOnly.FromDateTime(DateTime.Today.AddDays(15)),
        PaidEmiCount = paidEmiCount,
        OverdueEmiCount = 0,
        Emis = [],
        StatusHistory = []
    };

    private void SetupSuccess(LoanDetailDto? dto = null)
    {
        var loan = dto ?? BuildLoan();
        _loansApiMock
            .Setup(x => x.GetLoanAsync(It.IsAny<Guid>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(ApiResponse<LoanDetailDto>.Ok(loan));
    }

    private void SetupFailure(string message = "Loan not found")
    {
        _loansApiMock
            .Setup(x => x.GetLoanAsync(It.IsAny<Guid>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(ApiResponse<LoanDetailDto>.Fail(message));
    }

    private void SetupException(Exception ex)
    {
        _loansApiMock
            .Setup(x => x.GetLoanAsync(It.IsAny<Guid>(), It.IsAny<CancellationToken>()))
            .ThrowsAsync(ex);
    }

    // ── Loading ───────────────────────────────────────────────────────────────

    [Fact]
    public void LoanDetail_OnInit_CallsGetLoanAsync()
    {
        var loanId = Guid.NewGuid();
        SetupSuccess();

        _ctx.RenderComponent<LoanDetail>(p => p.Add(x => x.LoanId, loanId));

        // Blazor may invoke OnInitializedAsync AND OnParametersSetAsync on first render,
        // so we assert at least once rather than exactly once.
        _loansApiMock.Verify(
            x => x.GetLoanAsync(loanId, It.IsAny<CancellationToken>()),
            Times.AtLeastOnce);
    }

    [Fact]
    public void LoanDetail_OnSuccess_RendersLoanNumber()
    {
        SetupSuccess(BuildLoan());
        var cut = _ctx.RenderComponent<LoanDetail>(p => p.Add(x => x.LoanId, Guid.NewGuid()));

        cut.Markup.Should().Contain("LN-2024-001");
    }

    [Fact]
    public void LoanDetail_OnSuccess_NoErrorVisible()
    {
        SetupSuccess();
        var cut = _ctx.RenderComponent<LoanDetail>(p => p.Add(x => x.LoanId, Guid.NewGuid()));

        cut.Markup.Should().NotContain("An error occurred");
    }

    // ── Failure paths ─────────────────────────────────────────────────────────

    [Fact]
    public void LoanDetail_OnApiFailure_ShowsErrorMessage()
    {
        SetupFailure("Access denied");
        var cut = _ctx.RenderComponent<LoanDetail>(p => p.Add(x => x.LoanId, Guid.NewGuid()));

        cut.Markup.Should().Contain("Access denied");
    }

    [Fact]
    public void LoanDetail_OnApiFailure_WithNullMessage_ShowsFallback()
    {
        _loansApiMock
            .Setup(x => x.GetLoanAsync(It.IsAny<Guid>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new ApiResponse<LoanDetailDto> { Success = false, Message = null });

        var cut = _ctx.RenderComponent<LoanDetail>(p => p.Add(x => x.LoanId, Guid.NewGuid()));

        cut.Markup.Should().Contain("Failed to load loan details");
    }

    [Fact]
    public void LoanDetail_OnException_ShowsExceptionMessage()
    {
        SetupException(new UnauthorizedAccessException("Forbidden"));
        var cut = _ctx.RenderComponent<LoanDetail>(p => p.Add(x => x.LoanId, Guid.NewGuid()));

        cut.Markup.Should().Contain("Forbidden");
    }

    // ── Breadcrumbs ───────────────────────────────────────────────────────────

    [Fact]
    public void LoanDetail_OnInit_BreadcrumbsContainMyLoansLink()
    {
        SetupSuccess();
        var cut = _ctx.RenderComponent<LoanDetail>(p => p.Add(x => x.LoanId, Guid.NewGuid()));

        // Breadcrumbs are rendered as links — "My Loans" link should be present
        cut.Markup.Should().Contain("My Loans");
    }

    [Fact]
    public void LoanDetail_OnSuccessLoad_BreadcrumbUpdatedWithLoanNumber()
    {
        SetupSuccess(BuildLoan());
        var cut = _ctx.RenderComponent<LoanDetail>(p => p.Add(x => x.LoanId, Guid.NewGuid()));

        // After load, breadcrumb should contain the loan number
        cut.Markup.Should().Contain("LN-2024-001");
    }

    // ── Re-load on parameter change ───────────────────────────────────────────

    [Fact]
    public void LoanDetail_WhenLoanIdChanges_ReloadsData()
    {
        var firstId = Guid.NewGuid();
        var secondId = Guid.NewGuid();

        // Setup returns different loans for different IDs
        var firstLoan = BuildLoan(id: firstId);
        var secondLoan = BuildLoan(id: secondId);

        _loansApiMock
            .Setup(x => x.GetLoanAsync(firstId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(ApiResponse<LoanDetailDto>.Ok(firstLoan));
        _loansApiMock
            .Setup(x => x.GetLoanAsync(secondId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(ApiResponse<LoanDetailDto>.Ok(secondLoan));

        var cut = _ctx.RenderComponent<LoanDetail>(p => p.Add(x => x.LoanId, firstId));

        // Navigate to a different loan
        cut.SetParametersAndRender(p => p.Add(x => x.LoanId, secondId));

        _loansApiMock.Verify(
            x => x.GetLoanAsync(secondId, It.IsAny<CancellationToken>()),
            Times.Once);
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
        var method = typeof(LoanDetail).GetMethod(
            "GetLoanStatusColor",
            System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static);

        method.Should().NotBeNull();
        var actual = (Color)method!.Invoke(null, [status])!;
        actual.Should().Be(expected);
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
        var method = typeof(LoanDetail).GetMethod(
            "GetEmiStatusColor",
            System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static);

        method.Should().NotBeNull();
        var actual = (Color)method!.Invoke(null, [status])!;
        actual.Should().Be(expected);
    }

    [Fact]
    public void GetEmiStatusColor_UnknownStatus_ReturnsDefault()
    {
        var method = typeof(LoanDetail).GetMethod(
            "GetEmiStatusColor",
            System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static);

        var actual = (Color)method!.Invoke(null, [(EmiStatus)99])!;
        actual.Should().Be(Color.Default);
    }

    // ── GetProgressPct ────────────────────────────────────────────────────────

    [Fact]
    public void GetProgressPct_WithPaidEmis_ReturnsCorrectPercentage()
    {
        var loan = BuildLoan(paidEmiCount: 6, tenureMonths: 24);
        var method = typeof(LoanDetail).GetMethod(
            "GetProgressPct",
            System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static);

        method.Should().NotBeNull();
        var actual = (double)method!.Invoke(null, [loan])!;
        actual.Should().BeApproximately(25.0, precision: 0.01); // 6/24 * 100 = 25%
    }

    [Fact]
    public void GetProgressPct_WithZeroTenure_ReturnsZero()
    {
        var loan = BuildLoan(paidEmiCount: 0, tenureMonths: 0);
        var method = typeof(LoanDetail).GetMethod(
            "GetProgressPct",
            System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static);

        var actual = (double)method!.Invoke(null, [loan])!;
        actual.Should().Be(0.0, because: "division by zero tenure must return 0");
    }

    [Fact]
    public void GetProgressPct_FullyPaid_Returns100Percent()
    {
        var loan = BuildLoan(paidEmiCount: 24, tenureMonths: 24);
        var method = typeof(LoanDetail).GetMethod(
            "GetProgressPct",
            System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static);

        var actual = (double)method!.Invoke(null, [loan])!;
        actual.Should().BeApproximately(100.0, precision: 0.01);
    }
}
