using System;
using System.Threading;
using Bunit;
using FluentAssertions;
using Microsoft.Extensions.DependencyInjection;
using Moq;
using VelocityCredit.ApiClient.Services;
using VelocityCredit.Contracts.Common;
using VelocityCredit.Contracts.Lending;
using VelocityCredit.Ui.Pages;
using VelocityCredit.Ui.Tests.TestInfrastructure;
using Xunit;

namespace VelocityCredit.Ui.Tests.Pages;

/// <summary>
/// Unit tests for the <see cref="EmiCalculator"/> page code-behind.
/// Verifies auto-calculation on init, success/failure paths, and parameter change handling.
/// </summary>
public sealed class EmiCalculatorPageTests : IDisposable
{
    private readonly TestContext _ctx;
    private readonly Mock<ILoanProductsApiClient> _productsApiMock;

    public EmiCalculatorPageTests()
    {
        _ctx = UiTestContextFactory.Create();
        _productsApiMock = new Mock<ILoanProductsApiClient>();
        _ctx.Services.AddSingleton(_productsApiMock.Object);
    }

    public void Dispose() => _ctx.Dispose();

    // ── Helpers ───────────────────────────────────────────────────────────────

    private static EmiCalculationDto BuildEmiResult(
        decimal principal = 500_000m,
        decimal rate = 12m,
        int tenure = 24) => new()
    {
        PrincipalAmount = principal,
        InterestRatePerAnnum = rate,
        TenureMonths = tenure,
        EmiAmount = 23_537m,
        TotalInterest = 64_888m,
        TotalPayable = 564_888m
    };

    private void SetupSuccess(EmiCalculationDto? dto = null)
    {
        _productsApiMock
            .Setup(x => x.CalculateEmiAsync(
                It.IsAny<decimal>(),
                It.IsAny<decimal>(),
                It.IsAny<int>(),
                It.IsAny<CancellationToken>()))
            .ReturnsAsync(ApiResponse<EmiCalculationDto>.Ok(dto ?? BuildEmiResult()));
    }

    private void SetupFailure(string message = "Calculation failed")
    {
        _productsApiMock
            .Setup(x => x.CalculateEmiAsync(
                It.IsAny<decimal>(),
                It.IsAny<decimal>(),
                It.IsAny<int>(),
                It.IsAny<CancellationToken>()))
            .ReturnsAsync(ApiResponse<EmiCalculationDto>.Fail(message));
    }

    private void SetupException(Exception ex)
    {
        _productsApiMock
            .Setup(x => x.CalculateEmiAsync(
                It.IsAny<decimal>(),
                It.IsAny<decimal>(),
                It.IsAny<int>(),
                It.IsAny<CancellationToken>()))
            .ThrowsAsync(ex);
    }

    // ── Auto-calculate on init ────────────────────────────────────────────────

    [Fact]
    public void EmiCalculator_OnInit_CallsCalculateAsync()
    {
        SetupSuccess();
        _ctx.RenderComponent<EmiCalculator>();

        _productsApiMock.Verify(
            x => x.CalculateEmiAsync(
                It.IsAny<decimal>(),
                It.IsAny<decimal>(),
                It.IsAny<int>(),
                It.IsAny<CancellationToken>()),
            Times.Once);
    }

    [Fact]
    public void EmiCalculator_OnInit_PassesDefaultValues()
    {
        // Default: loanAmount=500000, interestRate=12, tenureMonths=24
        SetupSuccess();
        _ctx.RenderComponent<EmiCalculator>();

        _productsApiMock.Verify(
            x => x.CalculateEmiAsync(500_000m, 12m, 24, It.IsAny<CancellationToken>()),
            Times.Once);
    }

    // ── Success path ──────────────────────────────────────────────────────────

    [Fact]
    public void EmiCalculator_OnSuccess_RendersEmiAmount()
    {
        var dto = BuildEmiResult();
        SetupSuccess(dto);
        var cut = _ctx.RenderComponent<EmiCalculator>();

        // EMI amount should appear in the rendered markup
        cut.Markup.Should().Contain("23,537");
    }

    [Fact]
    public void EmiCalculator_OnSuccess_NoErrorMessageVisible()
    {
        SetupSuccess();
        var cut = _ctx.RenderComponent<EmiCalculator>();

        cut.Markup.Should().NotContain("An error occurred");
    }

    // ── Failure path ──────────────────────────────────────────────────────────

    [Fact]
    public void EmiCalculator_OnApiFailure_ShowsErrorMessage()
    {
        SetupFailure("Rate limit exceeded");
        var cut = _ctx.RenderComponent<EmiCalculator>();

        cut.Markup.Should().Contain("Rate limit exceeded");
    }

    [Fact]
    public void EmiCalculator_OnApiFailure_WithNullMessage_ShowsFallback()
    {
        _productsApiMock
            .Setup(x => x.CalculateEmiAsync(
                It.IsAny<decimal>(),
                It.IsAny<decimal>(),
                It.IsAny<int>(),
                It.IsAny<CancellationToken>()))
            .ReturnsAsync(new ApiResponse<EmiCalculationDto> { Success = false, Message = null });

        var cut = _ctx.RenderComponent<EmiCalculator>();

        cut.Markup.Should().Contain("Calculation failed");
    }

    [Fact]
    public void EmiCalculator_OnException_ShowsExceptionMessage()
    {
        SetupException(new TimeoutException("Request timed out"));
        var cut = _ctx.RenderComponent<EmiCalculator>();

        cut.Markup.Should().Contain("Request timed out");
    }

    [Fact]
    public void EmiCalculator_OnException_ClearsResult()
    {
        SetupException(new InvalidOperationException("boom"));
        var cut = _ctx.RenderComponent<EmiCalculator>();

        // result should be null → no EMI amount in markup
        cut.Markup.Should().NotContain("23,537");
    }

    // ── OnParameterChangedAsync ───────────────────────────────────────────────

    [Fact]
    public void EmiCalculator_OnParameterChangedAsync_TriggersAnotherCalculation()
    {
        SetupSuccess();
        var cut = _ctx.RenderComponent<EmiCalculator>();

        // Simulate calling OnParameterChangedAsync (the method invoked by slider @bind-Value:after)
        cut.InvokeAsync(() =>
        {
            var method = typeof(EmiCalculator).GetMethod(
                "OnParameterChangedAsync",
                System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
            return (System.Threading.Tasks.Task)method!.Invoke(cut.Instance, null)!;
        });

        _productsApiMock.Verify(
            x => x.CalculateEmiAsync(
                It.IsAny<decimal>(),
                It.IsAny<decimal>(),
                It.IsAny<int>(),
                It.IsAny<CancellationToken>()),
            Times.AtLeast(2));
    }
}
