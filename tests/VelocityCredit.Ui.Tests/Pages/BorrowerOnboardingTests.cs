using System.Reflection;
using FluentAssertions;
using VelocityCredit.Contracts.Lending;
using VelocityCredit.Domain.Enums;
using VelocityCredit.Ui.Pages;
using Xunit;

namespace VelocityCredit.Ui.Tests.Pages;

/// <summary>
/// Targeted regression tests for <see cref="BorrowerOnboarding"/>.
///
/// These intentionally avoid bUnit rendering — the wizard's render tree is
/// large and expensive to set up, but the bug we're guarding against
/// (an out-of-range substring on the Review step) is a pure property bug we
/// can exercise via reflection.
/// </summary>
[Trait("Category", "Unit")]
[Trait("Component", "BorrowerOnboarding")]
public sealed class BorrowerOnboardingTests
{
    private const BindingFlags InstanceNonPublic =
        BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public;

    [Fact]
    public void AadhaarLastFourForReview_WhenModelHasFullAadhaar_ReturnsLastFour()
    {
        var page = new BorrowerOnboarding();
        SetModelAadhaar(page, "123412341234");

        GetAadhaarLastFourForReview(page).Should().Be("1234");
    }

    [Fact]
    public void AadhaarLastFourForReview_WhenModelEmpty_ReturnsProfileLastFour()
    {
        var page = new BorrowerOnboarding();
        SetModelAadhaar(page, string.Empty);
        SetExistingProfile(page, new BorrowerProfileDto
        {
            Id = Guid.NewGuid(),
            AadhaarLastFourDigits = "9876",
            KycStatus = KycStatus.Pending,
        });

        GetAadhaarLastFourForReview(page).Should().Be("9876");
    }

    [Fact]
    public void AadhaarLastFourForReview_WhenBothEmpty_ReturnsEmptyAndDoesNotThrow()
    {
        // This is the exact case that previously raised
        // ArgumentOutOfRangeException("startIndex = -4") on the Review step
        // when a user resumed onboarding with only the masked Aadhaar in
        // their profile and no full Aadhaar typed into the form.
        var page = new BorrowerOnboarding();
        SetModelAadhaar(page, string.Empty);

        var act = () => GetAadhaarLastFourForReview(page);

        act.Should().NotThrow();
        act().Should().BeEmpty();
    }

    [Fact]
    public void AadhaarLastFourForReview_WhenModelShorterThanFour_FallsBackToProfile()
    {
        var page = new BorrowerOnboarding();
        SetModelAadhaar(page, "12"); // partial typing
        SetExistingProfile(page, new BorrowerProfileDto
        {
            Id = Guid.NewGuid(),
            AadhaarLastFourDigits = "5555",
            KycStatus = KycStatus.Pending,
        });

        GetAadhaarLastFourForReview(page).Should().Be("5555");
    }

    // ── Reflection helpers ────────────────────────────────────────────────────

    private static string GetAadhaarLastFourForReview(BorrowerOnboarding page)
    {
        var prop = typeof(BorrowerOnboarding).GetProperty(
            "AadhaarLastFourForReview", InstanceNonPublic);
        prop.Should().NotBeNull();
        return (string)prop!.GetValue(page)!;
    }

    private static void SetModelAadhaar(BorrowerOnboarding page, string value)
    {
        var modelField = typeof(BorrowerOnboarding).GetField(
            "model", InstanceNonPublic);
        modelField.Should().NotBeNull();
        var model = modelField!.GetValue(page)!;
        var aadhaarProp = model.GetType().GetProperty("AadhaarNumber");
        aadhaarProp!.SetValue(model, value);
    }

    private static void SetExistingProfile(BorrowerOnboarding page, BorrowerProfileDto profile)
    {
        var field = typeof(BorrowerOnboarding).GetField(
            "existingProfile", InstanceNonPublic);
        field.Should().NotBeNull();
        field!.SetValue(page, profile);
    }
}
