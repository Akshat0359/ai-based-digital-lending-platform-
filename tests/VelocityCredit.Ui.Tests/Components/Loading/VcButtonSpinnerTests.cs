using Bunit;
using FluentAssertions;
using VelocityCredit.Ui.Components.Loading;
using Xunit;

namespace VelocityCredit.Ui.Tests.Components.Loading;

/// <summary>
/// bUnit tests for <see cref="VcButtonSpinner"/> — locks in the idle / busy
/// label swap and the presence of the inline ring indicator so button
/// consumers can rely on the visual contract.
/// </summary>
public sealed class VcButtonSpinnerTests
{
    [Fact]
    public void ButtonSpinner_Idle_ShowsLabel_AndNoRing()
    {
        using var ctx = new TestContext();

        var cut = ctx.RenderComponent<VcButtonSpinner>(p => p
            .Add(x => x.IsBusy, false)
            .Add(x => x.Label, "Save"));

        cut.Markup.Should().Contain("Save");
        cut.FindAll(".vc-btn-spinner-ring").Should().BeEmpty();
    }

    [Fact]
    public void ButtonSpinner_Busy_ShowsBusyLabel_AndRing()
    {
        using var ctx = new TestContext();

        var cut = ctx.RenderComponent<VcButtonSpinner>(p => p
            .Add(x => x.IsBusy, true)
            .Add(x => x.Label, "Save")
            .Add(x => x.BusyLabel, "Saving..."));

        cut.FindAll(".vc-btn-spinner-ring").Should().HaveCount(1);
        cut.Markup.Should().Contain("Saving...");
        cut.Markup.Should().NotContain(">Save<");
    }

    [Fact]
    public void ButtonSpinner_Busy_WithoutBusyLabel_FallsBackToIdleLabel()
    {
        using var ctx = new TestContext();

        var cut = ctx.RenderComponent<VcButtonSpinner>(p => p
            .Add(x => x.IsBusy, true)
            .Add(x => x.Label, "Submit"));

        cut.FindAll(".vc-btn-spinner-ring").Should().HaveCount(1);
        cut.Markup.Should().Contain("Submit");
    }
}
