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
/// Unit tests for the <see cref="LoanRecommendations"/> page code-behind.
/// Verifies loading states, API responses, and computed properties.
/// </summary>
public sealed class LoanRecommendationsPageTests : IDisposable
{
    private readonly TestContext _ctx;
    private readonly Mock<IAiApiClient> _aiApiMock;
    private readonly Mock<IBorrowerApiClient> _borrowerApiMock;

    private static readonly Guid TestBorrowerId = Guid.NewGuid();

    public LoanRecommendationsPageTests()
    {
        _ctx = UiTestContextFactory.Create();
        _aiApiMock = new Mock<IAiApiClient>();
        _borrowerApiMock = new Mock<IBorrowerApiClient>();

        _ctx.Services.AddSingleton(_aiApiMock.Object);
        _ctx.Services.AddSingleton(_borrowerApiMock.Object);
        UiTestContextFactory.SetAuthenticatedUser(_ctx, "test-user");

        SetupDefaultBorrowerProfile();
    }

    public void Dispose() => _ctx.Dispose();

    // ── Helpers ───────────────────────────────────────────────────────────

    private void SetupDefaultBorrowerProfile()
    {
        _borrowerApiMock
            .Setup(x => x.GetProfileAsync(It.IsAny<CancellationToken>()))
            .ReturnsAsync(ApiResponse<BorrowerProfileDto>.Ok(new BorrowerProfileDto { Id = TestBorrowerId }));
    }

    private void SetupRecommendations(List<RecommendationItemDto>? items = null)
    {
        var response = new LoanRecommendationResponseDto
        {
            BorrowerId = TestBorrowerId,
            Recommendations = items ?? [
                new RecommendationItemDto
                {
                    LoanProductId = Guid.NewGuid(),
                    ProductCode = "PL001",
                    ProductName = "Personal Loan",
                    Probability = 0.72m,
                    IsEligible = true,
                    Reasoning = "Strong profile match",
                    MinAmount = 50_000,
                    MaxAmount = 2_500_000,
                    InterestRateRange = "10% – 18%"
                },
                new RecommendationItemDto
                {
                    LoanProductId = Guid.NewGuid(),
                    ProductCode = "BL001",
                    ProductName = "Business Loan",
                    Probability = 0.18m,
                    IsEligible = false,
                    IneligibilityReason = "CIBIL 700 needed",
                    Reasoning = "Below threshold",
                    MinAmount = 100_000,
                    MaxAmount = 5_000_000,
                    InterestRateRange = "12% – 22%"
                }
            ],
            GeneratedAt = DateTimeOffset.UtcNow,
            ExpiresAt = DateTimeOffset.UtcNow.AddHours(23)
        };

        _aiApiMock
            .Setup(x => x.GetRecommendationsAsync(It.IsAny<Guid>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(ApiResponse<LoanRecommendationResponseDto>.Ok(response));
    }

    private void SetupRecommendationsFailure(string message = "Server error")
    {
        _aiApiMock
            .Setup(x => x.GetRecommendationsAsync(It.IsAny<Guid>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(ApiResponse<LoanRecommendationResponseDto>.Fail(message));
    }

    // ── Tests ─────────────────────────────────────────────────────────────

    [Fact]
    public void LoanRecommendations_OnInit_CallsBorrowerProfileAndRecommendations()
    {
        SetupRecommendations();
        _ctx.RenderComponent<LoanRecommendations>();

        _borrowerApiMock.Verify(x => x.GetProfileAsync(It.IsAny<CancellationToken>()), Times.Once);
        _aiApiMock.Verify(x => x.GetRecommendationsAsync(TestBorrowerId, It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public void LoanRecommendations_OnSuccess_ShowsProducts()
    {
        SetupRecommendations();
        var cut = _ctx.RenderComponent<LoanRecommendations>();

        cut.Markup.Should().Contain("Personal Loan");
        cut.Markup.Should().Contain("Business Loan");
    }

    [Fact]
    public void LoanRecommendations_OnSuccess_ShowsEligibilityStatus()
    {
        SetupRecommendations();
        var cut = _ctx.RenderComponent<LoanRecommendations>();

        cut.Markup.Should().Contain("eligible");
        cut.Markup.Should().Contain("CIBIL 700 needed");
    }

    [Fact]
    public void LoanRecommendations_OnApiFailure_ShowsErrorMessage()
    {
        SetupRecommendationsFailure("Service unavailable");
        var cut = _ctx.RenderComponent<LoanRecommendations>();

        cut.Markup.Should().Contain("Service unavailable");
    }

    [Fact]
    public void LoanRecommendations_OnException_ShowsErrorMessage()
    {
        _borrowerApiMock
            .Setup(x => x.GetProfileAsync(It.IsAny<CancellationToken>()))
            .ThrowsAsync(new InvalidOperationException("Connection refused"));

        var cut = _ctx.RenderComponent<LoanRecommendations>();

        cut.Markup.Should().Contain("Connection refused");
    }

    [Fact]
    public void LoanRecommendations_EmptyList_ShowsNoRecommendationsMessage()
    {
        SetupRecommendations([]);
        var cut = _ctx.RenderComponent<LoanRecommendations>();

        cut.Markup.Should().Contain("No recommendations available yet");
    }

    // ── Computed Properties ───────────────────────────────────────────────

    [Theory]
    [InlineData(0.7, Color.Success)]
    [InlineData(0.4, Color.Warning)]
    [InlineData(0.1, Color.Error)]
    public void GetMatchColor_ReturnsExpected(double probability, Color expected)
    {
        var method = typeof(LoanRecommendations).GetMethod(
            "GetMatchColor",
            System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.Public);
        method.Should().NotBeNull();
        var actual = (Color)method!.Invoke(null, [(decimal)probability])!;
        actual.Should().Be(expected);
    }

    [Theory]
    [InlineData(true, Color.Success)]
    [InlineData(false, Color.Error)]
    public void GetEligibilityColor_ReturnsExpected(bool isEligible, Color expected)
    {
        var method = typeof(LoanRecommendations).GetMethod(
            "GetEligibilityColor",
            System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.Public);
        method.Should().NotBeNull();
        var actual = (Color)method!.Invoke(null, [isEligible])!;
        actual.Should().Be(expected);
    }
}
