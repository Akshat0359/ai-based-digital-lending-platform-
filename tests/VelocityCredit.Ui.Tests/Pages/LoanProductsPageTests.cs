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
/// Unit tests for the <see cref="LoanProducts"/> page code-behind.
/// Verifies product loading, pagination, helper methods, and error paths.
/// </summary>
public sealed class LoanProductsPageTests : IDisposable
{
    private readonly TestContext _ctx;
    private readonly Mock<ILoanProductsApiClient> _productsApiMock;

    public LoanProductsPageTests()
    {
        _ctx = UiTestContextFactory.Create();
        _productsApiMock = new Mock<ILoanProductsApiClient>();
        _ctx.Services.AddSingleton(_productsApiMock.Object);
    }

    public void Dispose() => _ctx.Dispose();

    // ── Helpers ───────────────────────────────────────────────────────────────

    private static LoanProductDto BuildProduct(
        LoanProductType type = LoanProductType.Personal,
        string name = "Quick Personal") => new()
    {
        Id = Guid.NewGuid(),
        Name = name,
        Code = "PERS-01",
        Type = type,
        Description = "Fast personal loan",
        InterestRatePerAnnum = 14.5m,
        ProcessingFeePercent = 1m,
        MinAmount = 10_000m,
        MaxAmount = 500_000m,
        MinTenureMonths = 6,
        MaxTenureMonths = 60,
        MinAgeYears = 21,
        MaxAgeYears = 65,
        IsActive = true
    };

    private void SetupSuccess(List<LoanProductDto>? items = null, int page = 1, int total = 1)
    {
        var list = items ?? [BuildProduct()];
        var paged = PagedResult<LoanProductDto>.Create(list, page, 20, total);
        _productsApiMock
            .Setup(x => x.GetProductsAsync(It.IsAny<int>(), It.IsAny<int>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(ApiResponse<PagedResult<LoanProductDto>>.Ok(paged));
    }

    private void SetupFailure(string message = "Products unavailable")
    {
        _productsApiMock
            .Setup(x => x.GetProductsAsync(It.IsAny<int>(), It.IsAny<int>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(ApiResponse<PagedResult<LoanProductDto>>.Fail(message));
    }

    private void SetupException(Exception ex)
    {
        _productsApiMock
            .Setup(x => x.GetProductsAsync(It.IsAny<int>(), It.IsAny<int>(), It.IsAny<CancellationToken>()))
            .ThrowsAsync(ex);
    }

    // ── Loading ───────────────────────────────────────────────────────────────

    [Fact]
    public void LoanProducts_OnInit_CallsGetProductsAsync()
    {
        SetupSuccess();
        _ctx.RenderComponent<LoanProducts>();

        _productsApiMock.Verify(
            x => x.GetProductsAsync(1, 20, It.IsAny<CancellationToken>()),
            Times.Once);
    }

    [Fact]
    public void LoanProducts_OnSuccess_RendersProductName()
    {
        SetupSuccess([BuildProduct(name: "Education Booster")]);
        var cut = _ctx.RenderComponent<LoanProducts>();

        cut.Markup.Should().Contain("Education Booster");
    }

    [Fact]
    public void LoanProducts_OnSuccess_NoErrorVisible()
    {
        SetupSuccess();
        var cut = _ctx.RenderComponent<LoanProducts>();

        cut.Markup.Should().NotContain("An error occurred");
    }

    // ── Failure paths ─────────────────────────────────────────────────────────

    [Fact]
    public void LoanProducts_OnApiFailure_ShowsErrorMessage()
    {
        SetupFailure("Service down");
        var cut = _ctx.RenderComponent<LoanProducts>();

        cut.Markup.Should().Contain("Service down");
    }

    [Fact]
    public void LoanProducts_OnApiFailure_WithNullMessage_ShowsFallback()
    {
        _productsApiMock
            .Setup(x => x.GetProductsAsync(It.IsAny<int>(), It.IsAny<int>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new ApiResponse<PagedResult<LoanProductDto>> { Success = false, Message = null });

        var cut = _ctx.RenderComponent<LoanProducts>();

        cut.Markup.Should().Contain("Failed to load loan products");
    }

    [Fact]
    public void LoanProducts_OnException_ShowsExceptionMessage()
    {
        SetupException(new HttpRequestException("Connection refused"));
        var cut = _ctx.RenderComponent<LoanProducts>();

        cut.Markup.Should().Contain("Connection refused");
    }

    // ── GetProductColor ───────────────────────────────────────────────────────

    [Theory]
    [InlineData(LoanProductType.Personal, Color.Primary)]
    [InlineData(LoanProductType.Business, Color.Secondary)]
    [InlineData(LoanProductType.Education, Color.Info)]
    [InlineData(LoanProductType.Emergency, Color.Warning)]
    public void GetProductColor_ReturnsExpectedColor(LoanProductType type, Color expected)
    {
        var method = typeof(LoanProducts).GetMethod(
            "GetProductColor",
            System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static);

        method.Should().NotBeNull("GetProductColor static method must exist");
        var actual = (Color)method!.Invoke(null, [type])!;
        actual.Should().Be(expected);
    }

    [Fact]
    public void GetProductColor_UnknownType_ReturnsDefault()
    {
        var method = typeof(LoanProducts).GetMethod(
            "GetProductColor",
            System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static);

        var actual = (Color)method!.Invoke(null, [(LoanProductType)99])!;
        actual.Should().Be(Color.Default);
    }

    // ── GetProductIcon ────────────────────────────────────────────────────────

    [Theory]
    [InlineData(LoanProductType.Personal)]
    [InlineData(LoanProductType.Business)]
    [InlineData(LoanProductType.Education)]
    [InlineData(LoanProductType.Emergency)]
    public void GetProductIcon_ReturnsNonEmptySvgPath(LoanProductType type)
    {
        // MudBlazor icon constants are SVG path strings, not icon name strings.
        // We verify each known type returns a non-empty SVG path.
        var method = typeof(LoanProducts).GetMethod(
            "GetProductIcon",
            System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static);

        method.Should().NotBeNull();
        var actual = (string)method!.Invoke(null, [type])!;
        actual.Should().NotBeNullOrWhiteSpace(because: $"GetProductIcon({type}) must return a non-empty MudBlazor SVG icon path");
    }

    [Fact]
    public void GetProductIcon_ReturnsDifferentIconPerType()
    {
        // Each known product type must map to a distinct SVG icon path.
        var method = typeof(LoanProducts).GetMethod(
            "GetProductIcon",
            System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static);

        var icons = new[]
        {
            (string)method!.Invoke(null, [LoanProductType.Personal])!,
            (string)method!.Invoke(null, [LoanProductType.Business])!,
            (string)method!.Invoke(null, [LoanProductType.Education])!,
            (string)method!.Invoke(null, [LoanProductType.Emergency])!,
        };

        icons.Should().OnlyHaveUniqueItems(because: "each loan product type should map to a distinct icon");
    }

    [Fact]
    public void GetProductIcon_UnknownType_ReturnsNonEmptyFallback()
    {
        // Unknown types should return the default AccountBalance icon (a non-empty SVG path).
        var method = typeof(LoanProducts).GetMethod(
            "GetProductIcon",
            System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static);

        var actual = (string)method!.Invoke(null, [(LoanProductType)99])!;
        actual.Should().NotBeNullOrWhiteSpace(because: "unknown product types must return a non-empty fallback icon");
    }

    // ── Pagination ────────────────────────────────────────────────────────────

    [Fact]
    public void LoanProducts_OnPageChanged_LoadsNewPage()
    {
        SetupSuccess(page: 1, total: 40); // 40 items → 2 pages at PageSize=20
        var cut = _ctx.RenderComponent<LoanProducts>();

        // Trigger page 2
        cut.InvokeAsync(() =>
        {
            var method = typeof(LoanProducts).GetMethod(
                "OnPageChangedAsync",
                System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
            return (System.Threading.Tasks.Task)method!.Invoke(cut.Instance, [2])!;
        });

        _productsApiMock.Verify(
            x => x.GetProductsAsync(2, 20, It.IsAny<CancellationToken>()),
            Times.Once);
    }
}
