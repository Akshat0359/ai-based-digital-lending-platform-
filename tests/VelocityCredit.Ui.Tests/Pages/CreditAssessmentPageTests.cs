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
using VelocityCredit.Contracts.AI;
using VelocityCredit.Contracts.Common;
using VelocityCredit.Contracts.Lending;
using VelocityCredit.Ui.Pages;
using VelocityCredit.Ui.Tests.TestInfrastructure;
using Xunit;

namespace VelocityCredit.Ui.Tests.Pages;

/// <summary>
/// Unit tests for the <see cref="CreditAssessment"/> page code-behind.
/// Verifies loading states, API success/failure paths, and computed properties.
/// </summary>
public sealed class CreditAssessmentPageTests : IDisposable
{
    private readonly TestContext _ctx;
    private readonly Mock<IAiApiClient> _aiApiMock;
    private readonly Mock<IBorrowerApiClient> _borrowerApiMock;
    private readonly Mock<ILoanProductsApiClient> _productsApiMock;

    private static readonly Guid TestBorrowerId = Guid.NewGuid();

    public CreditAssessmentPageTests()
    {
        _ctx = UiTestContextFactory.Create();
        _aiApiMock = new Mock<IAiApiClient>();
        _borrowerApiMock = new Mock<IBorrowerApiClient>();
        _productsApiMock = new Mock<ILoanProductsApiClient>();

        _ctx.Services.AddSingleton(_aiApiMock.Object);
        _ctx.Services.AddSingleton(_borrowerApiMock.Object);
        _ctx.Services.AddSingleton(_productsApiMock.Object);
        UiTestContextFactory.SetAuthenticatedUser(_ctx, "test-user");

        // MudSelect requires MudPopoverProvider in the render tree
        _ctx.RenderComponent<MudPopoverProvider>();

        SetupDefaultBorrowerProfile();
        SetupDefaultProducts();
    }

    public void Dispose() => _ctx.Dispose();

    // ── Helpers ───────────────────────────────────────────────────────────

    private void SetupDefaultBorrowerProfile()
    {
        _borrowerApiMock
            .Setup(x => x.GetProfileAsync(It.IsAny<CancellationToken>()))
            .ReturnsAsync(ApiResponse<BorrowerProfileDto>.Ok(new BorrowerProfileDto { Id = TestBorrowerId }));
    }

    private void SetupDefaultProducts()
    {
        var products = new PagedResult<LoanProductDto>
        {
            Items = [new LoanProductDto { Id = Guid.NewGuid(), Name = "Personal Loan" }],
            TotalCount = 1,
            PageNumber = 1,
            PageSize = 50
        };
        _productsApiMock
            .Setup(x => x.GetProductsAsync(It.IsAny<int>(), It.IsAny<int>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(ApiResponse<PagedResult<LoanProductDto>>.Ok(products));
    }

    private void SetupExistingAssessment(CreditAssessmentDto? dto = null)
    {
        var assessment = dto ?? new CreditAssessmentDto
        {
            Id = Guid.NewGuid(),
            BorrowerId = TestBorrowerId,
            VelocityScore = 742,
            RiskLevel = "Low",
            RiskFactors = ["Limited credit history"],
            ImprovementSuggestions = ["Diversify credit types"],
            ModelVersion = "credit_scoring_v1",
            AssessedAt = DateTimeOffset.UtcNow
        };

        _aiApiMock
            .Setup(x => x.GetCreditAssessmentByBorrowerAsync(It.IsAny<Guid>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(ApiResponse<CreditAssessmentDto>.Ok(assessment));
    }

    private void SetupNoExistingAssessment()
    {
        _aiApiMock
            .Setup(x => x.GetCreditAssessmentByBorrowerAsync(It.IsAny<Guid>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(ApiResponse<CreditAssessmentDto>.Fail("No assessment found"));
    }

    // ── Tests ─────────────────────────────────────────────────────────────

    [Fact]
    public void CreditAssessment_OnInit_CallsBorrowerProfile()
    {
        SetupExistingAssessment();
        _ctx.RenderComponent<CreditAssessment>();

        _borrowerApiMock.Verify(
            x => x.GetProfileAsync(It.IsAny<CancellationToken>()),
            Times.Once);
    }

    [Fact]
    public void CreditAssessment_OnSuccess_ShowsScore()
    {
        SetupExistingAssessment();
        var cut = _ctx.RenderComponent<CreditAssessment>();

        cut.Markup.Should().Contain("742");
        cut.Markup.Should().Contain("Low");
    }

    [Fact]
    public void CreditAssessment_OnApiFailure_ShowsErrorMessage()
    {
        _borrowerApiMock
            .Setup(x => x.GetProfileAsync(It.IsAny<CancellationToken>()))
            .ReturnsAsync(ApiResponse<BorrowerProfileDto>.Fail("Profile not found"));

        var cut = _ctx.RenderComponent<CreditAssessment>();

        cut.Markup.Should().Contain("Please complete your borrower profile first");
    }

    [Fact]
    public void CreditAssessment_OnException_ShowsExceptionMessage()
    {
        _borrowerApiMock
            .Setup(x => x.GetProfileAsync(It.IsAny<CancellationToken>()))
            .ThrowsAsync(new InvalidOperationException("Network timeout"));

        var cut = _ctx.RenderComponent<CreditAssessment>();

        cut.Markup.Should().Contain("Network timeout");
    }

    [Fact]
    public void CreditAssessment_NoExistingAssessment_ShowsScoringForm()
    {
        SetupNoExistingAssessment();
        var cut = _ctx.RenderComponent<CreditAssessment>();

        cut.Markup.Should().Contain("Get Score for a Loan Application");
    }

    // ── Computed Properties ───────────────────────────────────────────────

    [Theory]
    [InlineData("Low", Color.Success)]
    [InlineData("Medium", Color.Warning)]
    [InlineData("High", Color.Error)]
    [InlineData("VeryHigh", Color.Error)]
    [InlineData("Unknown", Color.Default)]
    public void GetRiskColor_ReturnsExpected(string riskLevel, Color expected)
    {
        var method = typeof(CreditAssessment).GetMethod(
            "GetRiskColor",
            System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.Public);
        method.Should().NotBeNull();
        var actual = (Color)method!.Invoke(null, [riskLevel])!;
        actual.Should().Be(expected);
    }

    [Theory]
    [InlineData("Low")]
    [InlineData("Medium")]
    [InlineData("High")]
    [InlineData("VeryHigh")]
    public void GetRiskIcon_ReturnsNonEmptyString(string riskLevel)
    {
        var method = typeof(CreditAssessment).GetMethod(
            "GetRiskIcon",
            System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.Public);
        method.Should().NotBeNull();
        var actual = (string)method!.Invoke(null, [riskLevel])!;
        actual.Should().NotBeNullOrWhiteSpace();
    }

    [Fact]
    public void DisplayScore_WithExistingAssessment_ReturnsScore()
    {
        SetupExistingAssessment();
        var cut = _ctx.RenderComponent<CreditAssessment>();

        var prop = typeof(CreditAssessment).GetProperty(
            "DisplayScore",
            System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.Public);
        prop.Should().NotBeNull();
        var actual = (int)prop!.GetValue(cut.Instance)!;
        actual.Should().Be(742);
    }

    [Fact]
    public void DisplayRiskLevel_WithExistingAssessment_ReturnsLevel()
    {
        SetupExistingAssessment();
        var cut = _ctx.RenderComponent<CreditAssessment>();

        var prop = typeof(CreditAssessment).GetProperty(
            "DisplayRiskLevel",
            System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.Public);
        prop.Should().NotBeNull();
        var actual = (string)prop!.GetValue(cut.Instance)!;
        actual.Should().Be("Low");
    }

    [Fact]
    public void HasScoreData_WithExistingAssessment_ReturnsTrue()
    {
        SetupExistingAssessment();
        var cut = _ctx.RenderComponent<CreditAssessment>();

        var prop = typeof(CreditAssessment).GetProperty(
            "HasScoreData",
            System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.Public);
        prop.Should().NotBeNull();
        var actual = (bool)prop!.GetValue(cut.Instance)!;
        actual.Should().BeTrue();
    }

    [Fact]
    public void HasScoreData_WithNoAssessment_ReturnsFalse()
    {
        SetupNoExistingAssessment();
        var cut = _ctx.RenderComponent<CreditAssessment>();

        var prop = typeof(CreditAssessment).GetProperty(
            "HasScoreData",
            System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.Public);
        prop.Should().NotBeNull();
        var actual = (bool)prop!.GetValue(cut.Instance)!;
        actual.Should().BeFalse();
    }

    [Fact]
    public void DisplayRiskFactors_WithExistingAssessment_ReturnsFactors()
    {
        SetupExistingAssessment();
        var cut = _ctx.RenderComponent<CreditAssessment>();

        var prop = typeof(CreditAssessment).GetProperty(
            "DisplayRiskFactors",
            System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.Public);
        prop.Should().NotBeNull();
        var actual = (List<string>)prop!.GetValue(cut.Instance)!;
        actual.Should().Contain("Limited credit history");
    }

    [Fact]
    public void DisplaySuggestions_WithExistingAssessment_ReturnsSuggestions()
    {
        SetupExistingAssessment();
        var cut = _ctx.RenderComponent<CreditAssessment>();

        var prop = typeof(CreditAssessment).GetProperty(
            "DisplaySuggestions",
            System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.Public);
        prop.Should().NotBeNull();
        var actual = (List<string>)prop!.GetValue(cut.Instance)!;
        actual.Should().Contain("Diversify credit types");
    }

    // ── EMI Calculation ───────────────────────────────────────────────────

    [Theory]
    [InlineData(500_000, 12, 24, 23_536.74)]  // standard EMI
    [InlineData(100_000, 0, 12, 8_333.33)]    // zero interest → principal / tenure
    [InlineData(0, 12, 24, 0)]                // zero principal → 0
    [InlineData(500_000, 12, 0, 0)]           // zero tenure → 0
    public void CalculateEmi_ReturnsExpected(decimal principal, decimal rate, int months, decimal expected)
    {
        var result = CreditAssessment.CalculateEmi(principal, rate, months);
        result.Should().BeApproximately(expected, 0.01m);
    }
}
