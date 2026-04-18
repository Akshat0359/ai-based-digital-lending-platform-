using Bunit;
using FluentAssertions;
using VelocityCredit.Ui.Components.Loading;
using Xunit;

namespace VelocityCredit.Ui.Tests.Components.Loading;

/// <summary>
/// bUnit tests for <see cref="VcSkeleton"/> — covers the variant/theme class
/// selection and the optional inline width/height style emission.
/// </summary>
public sealed class VcSkeletonTests
{
    [Theory]
    [InlineData(VcSkeleton.SkeletonVariant.Text,   "vc-skeleton-text")]
    [InlineData(VcSkeleton.SkeletonVariant.Title,  "vc-skeleton-title")]
    [InlineData(VcSkeleton.SkeletonVariant.Circle, "vc-skeleton-circle")]
    [InlineData(VcSkeleton.SkeletonVariant.Block,  "vc-skeleton-block")]
    public void Skeleton_Variant_EmitsExpectedClass(VcSkeleton.SkeletonVariant variant, string expected)
    {
        using var ctx = new TestContext();

        var cut = ctx.RenderComponent<VcSkeleton>(p => p.Add(x => x.Variant, variant));

        cut.Find(".vc-skeleton").ClassList.Should().Contain(expected);
    }

    [Fact]
    public void Skeleton_CustomVariant_DoesNotAddVariantClass()
    {
        using var ctx = new TestContext();

        var cut = ctx.RenderComponent<VcSkeleton>(p => p
            .Add(x => x.Variant, VcSkeleton.SkeletonVariant.Custom)
            .Add(x => x.Width, "80%")
            .Add(x => x.Height, "200px"));

        var root = cut.Find(".vc-skeleton");
        root.ClassList.Should().NotContain(new[]
        {
            "vc-skeleton-text",
            "vc-skeleton-title",
            "vc-skeleton-circle",
            "vc-skeleton-block"
        });
        root.GetAttribute("style").Should().Be("width:80%;height:200px");
    }

    [Fact]
    public void Skeleton_LightTheme_AppendsModifier()
    {
        using var ctx = new TestContext();

        var cut = ctx.RenderComponent<VcSkeleton>(p => p.Add(x => x.Light, true));

        cut.Find(".vc-skeleton").ClassList.Should().Contain("vc-skeleton-light");
    }

    [Fact]
    public void Skeleton_NoDimensions_OmitsStyleAttribute()
    {
        using var ctx = new TestContext();

        var cut = ctx.RenderComponent<VcSkeleton>();

        // When neither Width nor Height is supplied, the component should
        // not emit an empty style attribute.
        cut.Find(".vc-skeleton").HasAttribute("style").Should().BeFalse();
    }
}
