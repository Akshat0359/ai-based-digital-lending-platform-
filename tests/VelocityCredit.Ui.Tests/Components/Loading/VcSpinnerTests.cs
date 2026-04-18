using Bunit;
using FluentAssertions;
using VelocityCredit.Ui.Components.Loading;
using Xunit;

namespace VelocityCredit.Ui.Tests.Components.Loading;

/// <summary>
/// bUnit tests for <see cref="VcSpinner"/>.
///
/// The contract these tests lock in:
///   * A root element with the base class `vc-spinner`.
///   * A size modifier class for each <see cref="VcSpinner.SpinnerSize"/> value.
///   * A colour modifier class for every <see cref="VcSpinner.SpinnerColor"/>
///     value *except* <c>Inherit</c>, which must not add any colour class so
///     the CSS `currentColor` inheritance remains intact (see the comment on
///     `.vc-spinner` in `loading.css`).
///   * An accessible <c>role="status"</c> with a labelled announcement.
/// </summary>
public sealed class VcSpinnerTests
{
    [Fact]
    public void Spinner_DefaultRender_UsesMediumSize_AndNoColorModifier()
    {
        using var ctx = new TestContext();

        var cut = ctx.RenderComponent<VcSpinner>();

        var root = cut.Find(".vc-spinner");
        root.ClassList.Should().Contain("vc-spinner-md");
        // Inherit must not emit any vc-spinner-<color> class so currentColor
        // inheritance actually works.
        root.ClassList.Should().NotContain(new[]
        {
            "vc-spinner-primary",
            "vc-spinner-secondary",
            "vc-spinner-accent",
            "vc-spinner-on-dark",
            "vc-spinner-on-light"
        });
        root.GetAttribute("role").Should().Be("status");
        root.GetAttribute("aria-label").Should().Be("Loading");
        cut.Find(".vc-spinner-ring").Should().NotBeNull();
    }

    [Theory]
    [InlineData(VcSpinner.SpinnerSize.ExtraSmall, "vc-spinner-xs")]
    [InlineData(VcSpinner.SpinnerSize.Small,      "vc-spinner-sm")]
    [InlineData(VcSpinner.SpinnerSize.Medium,     "vc-spinner-md")]
    [InlineData(VcSpinner.SpinnerSize.Large,      "vc-spinner-lg")]
    [InlineData(VcSpinner.SpinnerSize.ExtraLarge, "vc-spinner-xl")]
    public void Spinner_SizeVariant_EmitsExpectedClass(VcSpinner.SpinnerSize size, string expectedClass)
    {
        using var ctx = new TestContext();

        var cut = ctx.RenderComponent<VcSpinner>(p => p.Add(x => x.Size, size));

        cut.Find(".vc-spinner").ClassList.Should().Contain(expectedClass);
    }

    [Theory]
    [InlineData(VcSpinner.SpinnerColor.Primary,   "vc-spinner-primary")]
    [InlineData(VcSpinner.SpinnerColor.Secondary, "vc-spinner-secondary")]
    [InlineData(VcSpinner.SpinnerColor.Accent,    "vc-spinner-accent")]
    [InlineData(VcSpinner.SpinnerColor.OnDark,    "vc-spinner-on-dark")]
    [InlineData(VcSpinner.SpinnerColor.OnLight,   "vc-spinner-on-light")]
    public void Spinner_ColorVariant_EmitsExpectedClass(VcSpinner.SpinnerColor color, string expectedClass)
    {
        using var ctx = new TestContext();

        var cut = ctx.RenderComponent<VcSpinner>(p => p.Add(x => x.Color, color));

        cut.Find(".vc-spinner").ClassList.Should().Contain(expectedClass);
    }

    [Fact]
    public void Spinner_CustomAriaLabel_AndClass_AreForwarded()
    {
        using var ctx = new TestContext();

        var cut = ctx.RenderComponent<VcSpinner>(p => p
            .Add(x => x.AriaLabel, "Fetching loans")
            .Add(x => x.Class, "my-extra"));

        var root = cut.Find(".vc-spinner");
        root.GetAttribute("aria-label").Should().Be("Fetching loans");
        root.ClassList.Should().Contain("my-extra");
    }
}
