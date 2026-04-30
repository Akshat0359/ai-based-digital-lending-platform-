using VelocityCredit.Domain.Entities.Payments;
using VelocityCredit.Domain.Enums;
using FluentAssertions;
using Xunit;

namespace VelocityCredit.UnitTests.Domain.Entities.Payments;

/// <summary>
/// Tests for the Phase-01 Razorpay-Completion additions to <see cref="AutoDebitMandate"/>:
/// charge telemetry (<c>LastChargedAt</c>, <c>LastChargeAmount</c>, <c>TotalChargedCount</c>),
/// per-product cap override (<c>MaxAmountOverride</c> / <c>EffectiveMaxAmount</c>), the
/// borrower consent FK, and <c>RecordCharge</c>.
/// </summary>
[Trait("Category", "Unit")]
[Trait("Feature", "Payments")]
[Trait("Entity", "AutoDebitMandate")]
public class AutoDebitMandateRazorpayCompletionTests
{
    [Fact]
    public void EffectiveMaxAmount_FallsBackToMaxAmount_WhenOverrideMissing()
    {
        var m = ActiveMandate(maxAmount: 15_000m);
        m.EffectiveMaxAmount.Should().Be(15_000m);
    }

    [Fact]
    public void EffectiveMaxAmount_UsesOverride_WhenSet()
    {
        var m = ActiveMandate(maxAmount: 15_000m);
        m.MaxAmountOverride = 25_000m;
        m.EffectiveMaxAmount.Should().Be(25_000m);
    }

    [Fact]
    public void EffectiveMaxAmount_IgnoresZeroOrNegativeOverride()
    {
        var m = ActiveMandate(maxAmount: 15_000m);
        m.MaxAmountOverride = 0m;
        m.EffectiveMaxAmount.Should().Be(15_000m);
        m.MaxAmountOverride = -1m;
        m.EffectiveMaxAmount.Should().Be(15_000m);
    }

    [Fact]
    public void RecordCharge_OnActiveMandate_UpdatesTelemetry()
    {
        var m = ActiveMandate(maxAmount: 15_000m);
        var when = DateTime.UtcNow;
        m.RecordCharge(10_000m, when);

        m.LastChargedAt.Should().Be(when);
        m.LastChargeAmount.Should().Be(10_000m);
        m.TotalChargedCount.Should().Be(1);
    }

    [Fact]
    public void RecordCharge_MultipleSuccessfulCharges_IncrementCount()
    {
        var m = ActiveMandate(maxAmount: 15_000m);
        m.RecordCharge(10_000m, DateTime.UtcNow);
        m.RecordCharge(11_000m, DateTime.UtcNow);
        m.RecordCharge(12_000m, DateTime.UtcNow);
        m.TotalChargedCount.Should().Be(3);
        m.LastChargeAmount.Should().Be(12_000m);
    }

    [Theory]
    [InlineData(MandateStatus.Created)]
    [InlineData(MandateStatus.Authenticated)]
    [InlineData(MandateStatus.Paused)]
    [InlineData(MandateStatus.Cancelled)]
    [InlineData(MandateStatus.Expired)]
    public void RecordCharge_FromNonActiveMandate_Throws(MandateStatus status)
    {
        var m = ActiveMandate(maxAmount: 15_000m);
        m.Status = status;
        var act = () => m.RecordCharge(10_000m, DateTime.UtcNow);
        act.Should().Throw<InvalidOperationException>();
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    public void RecordCharge_WithNonPositiveAmount_Throws(decimal amount)
    {
        var m = ActiveMandate(maxAmount: 15_000m);
        var act = () => m.RecordCharge(amount, DateTime.UtcNow);
        act.Should().Throw<ArgumentOutOfRangeException>();
    }

    [Fact]
    public void RecordCharge_ExceedingEffectiveCap_Throws()
    {
        var m = ActiveMandate(maxAmount: 15_000m);
        var act = () => m.RecordCharge(15_001m, DateTime.UtcNow);
        act.Should().Throw<InvalidOperationException>().WithMessage("*cap*");
    }

    [Fact]
    public void RecordCharge_AtExactCap_Allowed()
    {
        var m = ActiveMandate(maxAmount: 15_000m);
        var act = () => m.RecordCharge(15_000m, DateTime.UtcNow);
        act.Should().NotThrow();
    }

    [Fact]
    public void RecordCharge_HonoursOverrideCap_OverDefaultMax()
    {
        var m = ActiveMandate(maxAmount: 15_000m);
        m.MaxAmountOverride = 30_000m;

        var act = () => m.RecordCharge(20_000m, DateTime.UtcNow);
        act.Should().NotThrow();
        m.LastChargeAmount.Should().Be(20_000m);
    }

    [Fact]
    public void ConsentDocumentId_IsAssignable()
    {
        var m = ActiveMandate(maxAmount: 15_000m);
        var docId = Guid.NewGuid();
        m.ConsentDocumentId = docId;
        m.ConsentDocumentId.Should().Be(docId);
    }

    private static AutoDebitMandate ActiveMandate(decimal maxAmount) =>
        new()
        {
            LoanId = Guid.NewGuid(),
            BorrowerId = Guid.NewGuid(),
            MaxAmount = maxAmount,
            Status = MandateStatus.Active,
        };
}
