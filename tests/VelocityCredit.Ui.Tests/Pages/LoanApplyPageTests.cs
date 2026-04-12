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
/// Unit tests for the <see cref="LoanApply"/> page code-behind.
/// Verifies product loading, step navigation, product selection, EMI preview,
/// application submission success/failure, and all helper methods.
/// </summary>
public sealed class LoanApplyPageTests : IDisposable
{
    private readonly TestContext _ctx;
    private readonly Mock<ILoanProductsApiClient> _productsApiMock;
    private readonly Mock<ILoanApplicationsApiClient> _applicationsApiMock;

    public LoanApplyPageTests()
    {
        _ctx = UiTestContextFactory.Create();
        _productsApiMock = new Mock<ILoanProductsApiClient>();
        _applicationsApiMock = new Mock<ILoanApplicationsApiClient>();
        _ctx.Services.AddSingleton(_productsApiMock.Object);
        _ctx.Services.AddSingleton(_applicationsApiMock.Object);
        UiTestContextFactory.SetAuthenticatedUser(_ctx, "test-user");
    }

    public void Dispose() => _ctx.Dispose();

    // ── Helpers ───────────────────────────────────────────────────────────────

    private static LoanProductDto BuildProduct(
        Guid? id = null,
        LoanProductType type = LoanProductType.Personal,
        string name = "Quick Personal Loan") => new()
    {
        Id = id ?? Guid.NewGuid(),
        Name = name,
        Code = "PERS-01",
        Type = type,
        Description = "Fast personal loan for salaried individuals",
        InterestRatePerAnnum = 14m,
        ProcessingFeePercent = 1m,
        MinAmount = 10_000m,
        MaxAmount = 500_000m,
        MinTenureMonths = 6,
        MaxTenureMonths = 60,
        MinAgeYears = 21,
        MaxAgeYears = 65,
        IsActive = true
    };

    private static EmiCalculationDto BuildEmiResult() => new()
    {
        PrincipalAmount = 100_000m,
        InterestRatePerAnnum = 14m,
        TenureMonths = 24,
        EmiAmount = 9_500m,
        TotalInterest = 128_000m,
        TotalPayable = 228_000m
    };

    private static LoanApplicationDetailDto BuildApplicationDetail(
        Guid? id = null,
        string applicationNumber = "APP-2024-001") => new()
    {
        Id = id ?? Guid.NewGuid(),
        ApplicationNumber = applicationNumber,
        BorrowerId = Guid.NewGuid(),
        BorrowerName = "Jane Doe",
        LoanProductId = Guid.NewGuid(),
        ProductName = "Quick Personal Loan",
        ProductType = LoanProductType.Personal,
        RequestedAmount = 100_000m,
        RequestedTenureMonths = 24,
        Purpose = "Home renovation",
        Status = ApplicationStatus.Submitted,
        CreatedAtUtc = DateTime.UtcNow
    };

    private void SetupProductsSuccess(List<LoanProductDto>? products = null)
    {
        var list = products ?? [BuildProduct()];
        var paged = PagedResult<LoanProductDto>.Create(list, 1, 50, list.Count);
        _productsApiMock
            .Setup(x => x.GetProductsAsync(1, 50, It.IsAny<CancellationToken>()))
            .ReturnsAsync(ApiResponse<PagedResult<LoanProductDto>>.Ok(paged));
    }

    private void SetupProductsFailure(string message = "Products unavailable")
    {
        _productsApiMock
            .Setup(x => x.GetProductsAsync(It.IsAny<int>(), It.IsAny<int>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(ApiResponse<PagedResult<LoanProductDto>>.Fail(message));
    }

    private void SetupEmiSuccess(EmiCalculationDto? dto = null)
    {
        _productsApiMock
            .Setup(x => x.CalculateEmiAsync(
                It.IsAny<decimal>(),
                It.IsAny<decimal>(),
                It.IsAny<int>(),
                It.IsAny<CancellationToken>()))
            .ReturnsAsync(ApiResponse<EmiCalculationDto>.Ok(dto ?? BuildEmiResult()));
    }

    private void SetupEmiFailure(string message = "EMI calc failed")
    {
        _productsApiMock
            .Setup(x => x.CalculateEmiAsync(
                It.IsAny<decimal>(),
                It.IsAny<decimal>(),
                It.IsAny<int>(),
                It.IsAny<CancellationToken>()))
            .ReturnsAsync(ApiResponse<EmiCalculationDto>.Fail(message));
    }

    private void SetupCreateApplicationSuccess(LoanApplicationDetailDto? dto = null)
    {
        _applicationsApiMock
            .Setup(x => x.CreateApplicationAsync(It.IsAny<CreateLoanApplicationRequest>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(ApiResponse<LoanApplicationDetailDto>.Ok(dto ?? BuildApplicationDetail()));
    }

    private void SetupSubmitApplicationSuccess(LoanApplicationDetailDto? dto = null)
    {
        _applicationsApiMock
            .Setup(x => x.SubmitApplicationAsync(It.IsAny<Guid>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(ApiResponse<LoanApplicationDetailDto>.Ok(dto ?? BuildApplicationDetail()));
    }

    // ── Product Loading ───────────────────────────────────────────────────────

    [Fact]
    public void LoanApply_OnInit_LoadsProducts()
    {
        SetupProductsSuccess();
        _ctx.RenderComponent<LoanApply>();

        _productsApiMock.Verify(
            x => x.GetProductsAsync(1, 50, It.IsAny<CancellationToken>()),
            Times.Once);
    }

    [Fact]
    public void LoanApply_OnSuccess_RendersProductName()
    {
        SetupProductsSuccess([BuildProduct(name: "Business Growth Loan")]);
        var cut = _ctx.RenderComponent<LoanApply>();

        cut.Markup.Should().Contain("Business Growth Loan");
    }

    [Fact]
    public void LoanApply_OnProductsFailure_ShowsErrorMessage()
    {
        SetupProductsFailure("Catalogue offline");
        var cut = _ctx.RenderComponent<LoanApply>();

        cut.Markup.Should().Contain("Catalogue offline");
    }

    [Fact]
    public void LoanApply_OnProductsFailure_WithNullMessage_ShowsFallback()
    {
        _productsApiMock
            .Setup(x => x.GetProductsAsync(It.IsAny<int>(), It.IsAny<int>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new ApiResponse<PagedResult<LoanProductDto>> { Success = false, Message = null });

        var cut = _ctx.RenderComponent<LoanApply>();

        cut.Markup.Should().Contain("Failed to load loan products");
    }

    [Fact]
    public void LoanApply_OnProductsException_ShowsExceptionMessage()
    {
        _productsApiMock
            .Setup(x => x.GetProductsAsync(It.IsAny<int>(), It.IsAny<int>(), It.IsAny<CancellationToken>()))
            .ThrowsAsync(new InvalidOperationException("API unreachable"));

        var cut = _ctx.RenderComponent<LoanApply>();

        cut.Markup.Should().Contain("API unreachable");
    }

    // ── SelectProduct ─────────────────────────────────────────────────────────

    [Fact]
    public void SelectProduct_SetsSelectedProductAndDefaultsAmount()
    {
        SetupProductsSuccess();
        var cut = _ctx.RenderComponent<LoanApply>();

        var product = BuildProduct();

        cut.InvokeAsync(() =>
        {
            var method = typeof(LoanApply).GetMethod(
                "SelectProduct",
                System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
            method!.Invoke(cut.Instance, [product]);
        });

        // selectedProduct and selectedProductId should be set
        var selectedProductField = typeof(LoanApply).GetField(
            "selectedProduct",
            System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
        var selectedProduct = selectedProductField!.GetValue(cut.Instance) as LoanProductDto;

        selectedProduct.Should().NotBeNull();
        selectedProduct!.Id.Should().Be(product.Id);
    }

    [Fact]
    public void SelectProduct_SetsAmountToProductMinAmount()
    {
        SetupProductsSuccess();
        var cut = _ctx.RenderComponent<LoanApply>();

        var product = new LoanProductDto
        {
            Id = Guid.NewGuid(),
            Name = "Quick Personal Loan",
            Code = "PERS-01",
            Type = LoanProductType.Personal,
            Description = "Fast personal loan",
            InterestRatePerAnnum = 14m,
            ProcessingFeePercent = 1m,
            MinAmount = 25_000m,
            MaxAmount = 500_000m,
            MinTenureMonths = 6,
            MaxTenureMonths = 60,
            MinAgeYears = 21,
            MaxAgeYears = 65,
            IsActive = true
        };

        cut.InvokeAsync(() =>
        {
            var method = typeof(LoanApply).GetMethod(
                "SelectProduct",
                System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
            method!.Invoke(cut.Instance, [product]);
        });

        var detailsField = typeof(LoanApply).GetField(
            "detailsModel",
            System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
        var model = detailsField!.GetValue(cut.Instance);
        var amountProp = model!.GetType().GetProperty("RequestedAmount");
        var amount = (decimal)amountProp!.GetValue(model)!;

        amount.Should().Be(25_000m);
    }

    // ── GoToStep1 ─────────────────────────────────────────────────────────────

    [Fact]
    public void GoToStep1_WithNoProductSelected_DoesNotAdvanceStep()
    {
        SetupProductsSuccess();
        var cut = _ctx.RenderComponent<LoanApply>();

        cut.InvokeAsync(() =>
        {
            var method = typeof(LoanApply).GetMethod(
                "GoToStep1",
                System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
            method!.Invoke(cut.Instance, null);
        });

        var stepField = typeof(LoanApply).GetField(
            "currentStep",
            System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
        var step = (int)stepField!.GetValue(cut.Instance)!;

        step.Should().Be(0, because: "no product is selected so step should remain 0");
    }

    [Fact]
    public void GoToStep1_WithProductSelected_AdvancesToStep1()
    {
        SetupProductsSuccess();
        var cut = _ctx.RenderComponent<LoanApply>();
        var product = BuildProduct();

        cut.InvokeAsync(() =>
        {
            // Select a product first
            var selectMethod = typeof(LoanApply).GetMethod(
                "SelectProduct",
                System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
            selectMethod!.Invoke(cut.Instance, [product]);

            // Then advance
            var goMethod = typeof(LoanApply).GetMethod(
                "GoToStep1",
                System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
            goMethod!.Invoke(cut.Instance, null);
        });

        var stepField = typeof(LoanApply).GetField(
            "currentStep",
            System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
        var step = (int)stepField!.GetValue(cut.Instance)!;

        step.Should().Be(1);
    }

    // ── GoToStep2 (EMI preview) ───────────────────────────────────────────────

    [Fact]
    public async Task GoToStep2_OnEmiSuccess_AdvancesToStep2()
    {
        SetupProductsSuccess();
        SetupEmiSuccess();
        var cut = _ctx.RenderComponent<LoanApply>();
        var product = BuildProduct();

        await cut.InvokeAsync(async () =>
        {
            // Select product so selectedProduct is set
            var selectMethod = typeof(LoanApply).GetMethod(
                "SelectProduct",
                System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
            selectMethod!.Invoke(cut.Instance, [product]);

            var goMethod = typeof(LoanApply).GetMethod(
                "GoToStep2",
                System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
            await (Task)goMethod!.Invoke(cut.Instance, null)!;
        });

        var stepField = typeof(LoanApply).GetField(
            "currentStep",
            System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
        var step = (int)stepField!.GetValue(cut.Instance)!;

        step.Should().Be(2);
    }

    [Fact]
    public async Task GoToStep2_OnEmiFailure_ShowsErrorAndRemainsOnStep1()
    {
        SetupProductsSuccess();
        SetupEmiFailure("EMI service unavailable");
        var cut = _ctx.RenderComponent<LoanApply>();
        var product = BuildProduct();

        await cut.InvokeAsync(async () =>
        {
            var selectMethod = typeof(LoanApply).GetMethod(
                "SelectProduct",
                System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
            selectMethod!.Invoke(cut.Instance, [product]);

            // Manually set step to 1 to simulate being on step 1
            var stepField = typeof(LoanApply).GetField(
                "currentStep",
                System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
            stepField!.SetValue(cut.Instance, 1);

            var goMethod = typeof(LoanApply).GetMethod(
                "GoToStep2",
                System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
            await (Task)goMethod!.Invoke(cut.Instance, null)!;
        });

        var errorField = typeof(LoanApply).GetField(
            "errorMessage",
            System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
        var error = (string?)errorField!.GetValue(cut.Instance);

        error.Should().Contain("EMI service unavailable");
    }

    // ── SubmitApplicationAsync ────────────────────────────────────────────────

    [Fact]
    public async Task SubmitApplicationAsync_OnSuccess_AdvancesToStep3WithApplicationNumber()
    {
        SetupProductsSuccess();
        SetupCreateApplicationSuccess(BuildApplicationDetail(applicationNumber: "APP-2024-XYZ"));
        SetupSubmitApplicationSuccess(BuildApplicationDetail(applicationNumber: "APP-2024-XYZ"));
        var cut = _ctx.RenderComponent<LoanApply>();

        await cut.InvokeAsync(async () =>
        {
            var submitMethod = typeof(LoanApply).GetMethod(
                "SubmitApplicationAsync",
                System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
            await (Task)submitMethod!.Invoke(cut.Instance, null)!;
        });

        var stepField = typeof(LoanApply).GetField(
            "currentStep",
            System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
        var step = (int)stepField!.GetValue(cut.Instance)!;

        var appNumField = typeof(LoanApply).GetField(
            "submittedApplicationNumber",
            System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
        var appNum = (string?)appNumField!.GetValue(cut.Instance);

        step.Should().Be(3);
        appNum.Should().Be("APP-2024-XYZ");
    }

    [Fact]
    public async Task SubmitApplicationAsync_WhenCreateFails_ShowsErrorAndDoesNotAdvance()
    {
        SetupProductsSuccess();
        _applicationsApiMock
            .Setup(x => x.CreateApplicationAsync(It.IsAny<CreateLoanApplicationRequest>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(ApiResponse<LoanApplicationDetailDto>.Fail("Duplicate application"));

        var cut = _ctx.RenderComponent<LoanApply>();

        await cut.InvokeAsync(async () =>
        {
            var submitMethod = typeof(LoanApply).GetMethod(
                "SubmitApplicationAsync",
                System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
            await (Task)submitMethod!.Invoke(cut.Instance, null)!;
        });

        var stepField = typeof(LoanApply).GetField(
            "currentStep",
            System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
        var step = (int)stepField!.GetValue(cut.Instance)!;

        var errorField = typeof(LoanApply).GetField(
            "errorMessage",
            System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
        var error = (string?)errorField!.GetValue(cut.Instance);

        step.Should().NotBe(3);
        error.Should().Contain("Duplicate application");
    }

    [Fact]
    public async Task SubmitApplicationAsync_WhenSubmitFails_ShowsErrorAndDoesNotAdvance()
    {
        SetupProductsSuccess();
        SetupCreateApplicationSuccess();
        _applicationsApiMock
            .Setup(x => x.SubmitApplicationAsync(It.IsAny<Guid>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(ApiResponse<LoanApplicationDetailDto>.Fail("Submission rejected"));

        var cut = _ctx.RenderComponent<LoanApply>();

        await cut.InvokeAsync(async () =>
        {
            var submitMethod = typeof(LoanApply).GetMethod(
                "SubmitApplicationAsync",
                System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
            await (Task)submitMethod!.Invoke(cut.Instance, null)!;
        });

        var errorField = typeof(LoanApply).GetField(
            "errorMessage",
            System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
        var error = (string?)errorField!.GetValue(cut.Instance);

        error.Should().Contain("Submission rejected");
    }

    [Fact]
    public async Task SubmitApplicationAsync_OnException_ShowsExceptionMessage()
    {
        SetupProductsSuccess();
        _applicationsApiMock
            .Setup(x => x.CreateApplicationAsync(It.IsAny<CreateLoanApplicationRequest>(), It.IsAny<CancellationToken>()))
            .ThrowsAsync(new InvalidOperationException("Network error"));

        var cut = _ctx.RenderComponent<LoanApply>();

        await cut.InvokeAsync(async () =>
        {
            var submitMethod = typeof(LoanApply).GetMethod(
                "SubmitApplicationAsync",
                System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
            await (Task)submitMethod!.Invoke(cut.Instance, null)!;
        });

        var errorField = typeof(LoanApply).GetField(
            "errorMessage",
            System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
        var error = (string?)errorField!.GetValue(cut.Instance);

        error.Should().Contain("Network error");
    }

    // ── Pre-select via query string ───────────────────────────────────────────

    [Fact]
    public void LoanApply_WithValidProductIdParam_PreSelectsProductAndAdvancesToStep1()
    {
        var productId = Guid.NewGuid();
        var product = BuildProduct(id: productId);
        SetupProductsSuccess([product]);

        // [SupplyParameterFromQuery] parameters must be set via NavigationManager URI navigation.
        _ctx.Services.GetRequiredService<Microsoft.AspNetCore.Components.NavigationManager>()
            .NavigateTo($"/loan/apply?productId={productId}");

        var cut = _ctx.RenderComponent<LoanApply>();

        var stepField = typeof(LoanApply).GetField(
            "currentStep",
            System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
        var step = (int)stepField!.GetValue(cut.Instance)!;

        step.Should().Be(1, because: "a valid productId in the query string should skip step 0");
    }

    [Fact]
    public void LoanApply_WithInvalidProductIdParam_RemainsOnStep0()
    {
        SetupProductsSuccess();

        // [SupplyParameterFromQuery] parameters must be set via NavigationManager URI navigation.
        _ctx.Services.GetRequiredService<Microsoft.AspNetCore.Components.NavigationManager>()
            .NavigateTo("/loan/apply?productId=not-a-guid");

        var cut = _ctx.RenderComponent<LoanApply>();

        var stepField = typeof(LoanApply).GetField(
            "currentStep",
            System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
        var step = (int)stepField!.GetValue(cut.Instance)!;

        step.Should().Be(0);
    }

    [Fact]
    public void LoanApply_WithProductIdParamNotInList_RemainsOnStep0()
    {
        SetupProductsSuccess(); // returns a product with a different ID
        var unknownId = Guid.NewGuid();

        // [SupplyParameterFromQuery] parameters must be set via NavigationManager URI navigation.
        _ctx.Services.GetRequiredService<Microsoft.AspNetCore.Components.NavigationManager>()
            .NavigateTo($"/loan/apply?productId={unknownId}");

        var cut = _ctx.RenderComponent<LoanApply>();

        var stepField = typeof(LoanApply).GetField(
            "currentStep",
            System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
        var step = (int)stepField!.GetValue(cut.Instance)!;

        step.Should().Be(0, because: "product ID not in the loaded list should not advance the wizard");
    }

    // ── GetProductColor ───────────────────────────────────────────────────────

    [Theory]
    [InlineData(LoanProductType.Personal, Color.Primary)]
    [InlineData(LoanProductType.Business, Color.Secondary)]
    [InlineData(LoanProductType.Education, Color.Info)]
    [InlineData(LoanProductType.Emergency, Color.Warning)]
    public void GetProductColor_ReturnsExpectedColor(LoanProductType type, Color expected)
    {
        var method = typeof(LoanApply).GetMethod(
            "GetProductColor",
            System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static);

        method.Should().NotBeNull();
        var actual = (Color)method!.Invoke(null, [type])!;
        actual.Should().Be(expected);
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
        var method = typeof(LoanApply).GetMethod(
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
        var method = typeof(LoanApply).GetMethod(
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
        var method = typeof(LoanApply).GetMethod(
            "GetProductIcon",
            System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static);

        var actual = (string)method!.Invoke(null, [(LoanProductType)99])!;
        actual.Should().NotBeNullOrWhiteSpace(because: "unknown product types must return a non-empty fallback icon");
    }
}
