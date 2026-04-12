using VelocityCredit.Domain.ValueObjects;
using FluentAssertions;
using Xunit;

namespace VelocityCredit.UnitTests.Domain.ValueObjects;

[Trait("Category", "Unit")]
[Trait("Feature", "Payments")]
public class PaymentOrchestrationContextTests
{
    // ── Constructor ────────────────────────────────────────────────────────────

    [Fact]
    public void NewContext_HasDefaultValues()
    {
        var context = new PaymentOrchestrationContext();

        context.CorrelationId.Should().NotBeEmpty();
        context.CurrentStep.Should().Be("Initialised");
        context.Attributes.Should().BeEmpty();
        context.AuditTrail.Should().BeEmpty();
    }

    // ── AdvanceTo ─────────────────────────────────────────────────────────────

    [Fact]
    public void AdvanceTo_UpdatesCurrentStepAndAddsAuditEntry()
    {
        var context = new PaymentOrchestrationContext();

        context.AdvanceTo("Validate");

        context.CurrentStep.Should().Be("Validate");
        context.AuditTrail.Should().HaveCount(1);
        context.AuditTrail[0].Step.Should().Be("Validate");
        context.AuditTrail[0].Timestamp.Should().BeCloseTo(DateTimeOffset.UtcNow, TimeSpan.FromSeconds(5));
    }

    [Fact]
    public void AdvanceTo_MultipleSteps_MaintainsFullTrail()
    {
        var context = new PaymentOrchestrationContext();

        context.AdvanceTo("Validate");
        context.AdvanceTo("CreateOrder");
        context.AdvanceTo("Completed");

        context.CurrentStep.Should().Be("Completed");
        context.AuditTrail.Should().HaveCount(3);
        context.AuditTrail[0].Step.Should().Be("Validate");
        context.AuditTrail[1].Step.Should().Be("CreateOrder");
        context.AuditTrail[2].Step.Should().Be("Completed");
    }

    [Fact]
    public void AdvanceTo_WithNullStep_ThrowsArgumentException()
    {
        var context = new PaymentOrchestrationContext();
        var act = () => context.AdvanceTo(null!);
        act.Should().Throw<ArgumentException>();
    }

    [Fact]
    public void AdvanceTo_WithWhitespaceStep_ThrowsArgumentException()
    {
        var context = new PaymentOrchestrationContext();
        var act = () => context.AdvanceTo("  ");
        act.Should().Throw<ArgumentException>();
    }

    // ── Attributes ────────────────────────────────────────────────────────────

    [Fact]
    public void SetAttribute_StoresValue()
    {
        var context = new PaymentOrchestrationContext();
        context.SetAttribute("orderId", "order_123");

        context.Attributes.Should().ContainKey("orderId");
        context.Attributes["orderId"].Should().Be("order_123");
    }

    [Fact]
    public void SetAttribute_OverwritesExistingValue()
    {
        var context = new PaymentOrchestrationContext();
        context.SetAttribute("key", "value1");
        context.SetAttribute("key", "value2");

        context.Attributes["key"].Should().Be("value2");
    }

    [Fact]
    public void SetAttribute_WithNullKey_ThrowsArgumentException()
    {
        var context = new PaymentOrchestrationContext();
        var act = () => context.SetAttribute(null!, "value");
        act.Should().Throw<ArgumentException>();
    }

    [Fact]
    public void SetAttribute_WithWhitespaceKey_ThrowsArgumentException()
    {
        var context = new PaymentOrchestrationContext();
        var act = () => context.SetAttribute("  ", "value");
        act.Should().Throw<ArgumentException>();
    }

    [Fact]
    public void GetAttribute_WhenExists_ReturnsTypedValue()
    {
        var context = new PaymentOrchestrationContext();
        context.SetAttribute("amount", 10000m);

        var result = context.GetAttribute<decimal>("amount");
        result.Should().Be(10000m);
    }

    [Fact]
    public void GetAttribute_WhenMissing_ReturnsDefault()
    {
        var context = new PaymentOrchestrationContext();
        var result = context.GetAttribute<string>("nonexistent");
        result.Should().BeNull();
    }

    [Fact]
    public void GetAttribute_WithNullKey_ThrowsArgumentException()
    {
        var context = new PaymentOrchestrationContext();
        var act = () => context.GetAttribute<string>(null!);
        act.Should().Throw<ArgumentException>();
    }

    [Fact]
    public void GetAttribute_WithWhitespaceKey_ThrowsArgumentException()
    {
        var context = new PaymentOrchestrationContext();
        var act = () => context.GetAttribute<string>("  ");
        act.Should().Throw<ArgumentException>();
    }

    [Fact]
    public void GetAttribute_WhenWrongType_ReturnsDefault()
    {
        var context = new PaymentOrchestrationContext();
        context.SetAttribute("key", "string_value");

        var result = context.GetAttribute<int>("key");
        result.Should().Be(0);
    }

    // ── CorrelationId ─────────────────────────────────────────────────────────

    [Fact]
    public void CorrelationId_CanBeOverridden()
    {
        var customId = Guid.NewGuid();
        var context = new PaymentOrchestrationContext { CorrelationId = customId };
        context.CorrelationId.Should().Be(customId);
    }
}
