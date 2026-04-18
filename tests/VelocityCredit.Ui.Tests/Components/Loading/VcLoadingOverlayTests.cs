using Bunit;
using FluentAssertions;
using VelocityCredit.Ui.Components.Loading;
using Xunit;

namespace VelocityCredit.Ui.Tests.Components.Loading;

/// <summary>
/// bUnit tests for <see cref="VcLoadingOverlay"/>.
///
/// These tests pin the rendering contract consumers rely on:
///   * <c>IsVisible=false</c> renders nothing at all (zero DOM footprint so
///     the overlay is safe to leave permanently in markup).
///   * Variant selection maps to the expected modifier class and default
///     (translucent) must not leak extra class names.
///   * <c>IsFullScreen=true</c> adds the fixed-positioning modifier.
///   * Optional message / sub-message render when supplied and are omitted
///     when null or whitespace.
///   * A <c>role="status"</c> landmark with an accessible label is always
///     present when the overlay is visible.
/// </summary>
public sealed class VcLoadingOverlayTests
{
    [Fact]
    public void Overlay_IsVisibleFalse_RendersNothing()
    {
        using var ctx = new TestContext();

        var cut = ctx.RenderComponent<VcLoadingOverlay>(p => p.Add(x => x.IsVisible, false));

        cut.Markup.Trim().Should().BeEmpty();
    }

    [Fact]
    public void Overlay_DefaultRender_UsesTranslucentContainerVariant()
    {
        using var ctx = new TestContext();

        var cut = ctx.RenderComponent<VcLoadingOverlay>();

        var root = cut.Find(".vc-loading-overlay");
        root.GetAttribute("role").Should().Be("status");
        root.GetAttribute("aria-label").Should().Be("Loading");
        root.ClassList.Should().NotContain(new[]
        {
            "vc-loading-overlay-solid",
            "vc-loading-overlay-light",
            "vc-loading-overlay-fixed"
        });
    }

    [Theory]
    [InlineData(VcLoadingOverlay.OverlayVariant.Solid, "vc-loading-overlay-solid")]
    [InlineData(VcLoadingOverlay.OverlayVariant.Light, "vc-loading-overlay-light")]
    public void Overlay_Variant_EmitsExpectedClass(VcLoadingOverlay.OverlayVariant variant, string expected)
    {
        using var ctx = new TestContext();

        var cut = ctx.RenderComponent<VcLoadingOverlay>(p => p.Add(x => x.Variant, variant));

        cut.Find(".vc-loading-overlay").ClassList.Should().Contain(expected);
    }

    [Fact]
    public void Overlay_FullScreen_AddsFixedPositioningClass()
    {
        using var ctx = new TestContext();

        var cut = ctx.RenderComponent<VcLoadingOverlay>(p => p.Add(x => x.IsFullScreen, true));

        cut.Find(".vc-loading-overlay").ClassList.Should().Contain("vc-loading-overlay-fixed");
    }

    [Fact]
    public void Overlay_WithMessageAndSubMessage_RendersBoth()
    {
        using var ctx = new TestContext();

        var cut = ctx.RenderComponent<VcLoadingOverlay>(p => p
            .Add(x => x.Message, "Fetching your loans...")
            .Add(x => x.SubMessage, "This usually takes a moment"));

        cut.Find(".vc-loading-overlay-message").TextContent.Should().Be("Fetching your loans...");
        cut.Find(".vc-loading-overlay-submessage").TextContent.Should().Be("This usually takes a moment");
    }

    [Fact]
    public void Overlay_WithoutMessages_DoesNotRenderEmptyParagraphs()
    {
        using var ctx = new TestContext();

        var cut = ctx.RenderComponent<VcLoadingOverlay>();

        cut.FindAll(".vc-loading-overlay-message").Should().BeEmpty();
        cut.FindAll(".vc-loading-overlay-submessage").Should().BeEmpty();
    }

    [Fact]
    public void Overlay_AlwaysRendersSpinner()
    {
        using var ctx = new TestContext();

        var cut = ctx.RenderComponent<VcLoadingOverlay>();

        cut.FindAll(".vc-spinner").Should().HaveCount(1);
    }

    [Fact]
    public void Overlay_ExtraClass_IsAppendedToRoot()
    {
        using var ctx = new TestContext();

        var cut = ctx.RenderComponent<VcLoadingOverlay>(p => p.Add(x => x.Class, "my-section-loader"));

        cut.Find(".vc-loading-overlay").ClassList.Should().Contain("my-section-loader");
    }
}
