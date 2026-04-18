using Bunit;
using FluentAssertions;
using VelocityCredit.Ui.Components.Loading;
using Xunit;

namespace VelocityCredit.Ui.Tests.Components.Loading;

/// <summary>
/// bUnit tests for <see cref="VcLoadingScreen"/> — covers the default brand
/// content, the <c>IsHidden</c> fade-out toggle, and optional child content.
/// </summary>
public sealed class VcLoadingScreenTests
{
    [Fact]
    public void LoadingScreen_DefaultRender_ShowsBrandingAndProgress()
    {
        using var ctx = new TestContext();

        var cut = ctx.RenderComponent<VcLoadingScreen>();

        var root = cut.Find(".vc-boot-loader");
        root.GetAttribute("role").Should().Be("status");
        root.GetAttribute("aria-label").Should().Be("Loading application");
        root.ClassList.Should().NotContain("is-hidden");

        cut.Find(".vc-boot-loader-title").TextContent.Should().Be("VelocityCredit");
        cut.Find(".vc-boot-loader-subtitle").TextContent.Should().NotBeEmpty();
        cut.FindAll(".vc-boot-loader-bar").Should().HaveCount(1);
        cut.FindAll(".vc-boot-loader-dots").Should().HaveCount(1);
    }

    [Fact]
    public void LoadingScreen_IsHidden_AddsFadeOutClass()
    {
        using var ctx = new TestContext();

        var cut = ctx.RenderComponent<VcLoadingScreen>(p => p.Add(x => x.IsHidden, true));

        cut.Find(".vc-boot-loader").ClassList.Should().Contain("is-hidden");
    }

    [Fact]
    public void LoadingScreen_ShowDotsFalse_OmitsDots()
    {
        using var ctx = new TestContext();

        var cut = ctx.RenderComponent<VcLoadingScreen>(p => p.Add(x => x.ShowDots, false));

        cut.FindAll(".vc-boot-loader-dots").Should().BeEmpty();
    }

    [Fact]
    public void LoadingScreen_WithoutSubtitle_OmitsSubtitleParagraph()
    {
        using var ctx = new TestContext();

        var cut = ctx.RenderComponent<VcLoadingScreen>(p => p.Add(x => x.Subtitle, (string?)null));

        cut.FindAll(".vc-boot-loader-subtitle").Should().BeEmpty();
    }
}
