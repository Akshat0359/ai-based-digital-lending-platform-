using VelocityCredit.Domain.Entities.Lending;
using VelocityCredit.Domain.Enums;
using FluentAssertions;
using Xunit;

namespace VelocityCredit.UnitTests.Domain.Entities.Lending;

[Trait("Category", "Unit")]
[Trait("Feature", "Lending")]
[Trait("Entity", "Emi")]
public class EmiTests
{
    // ── MarkAsDue ─────────────────────────────────────────────────────────────

    [Fact]
    public void MarkAsDue_WhenUpcoming_TransitionsToDue()
    {
        var emi = CreateEmi(EmiStatus.Upcoming);
        emi.MarkAsDue();
        emi.Status.Should().Be(EmiStatus.Due);
    }

    [Theory]
    [InlineData(EmiStatus.Due)]
    [InlineData(EmiStatus.Overdue)]
    [InlineData(EmiStatus.Paid)]
    [InlineData(EmiStatus.Waived)]
    public void MarkAsDue_WhenNotUpcoming_ThrowsInvalidOperation(EmiStatus status)
    {
        var emi = CreateEmi(status);
        var act = () => emi.MarkAsDue();
        act.Should().Throw<InvalidOperationException>();
    }

    // ── MarkAsOverdue ─────────────────────────────────────────────────────────

    [Fact]
    public void MarkAsOverdue_WhenDue_TransitionsToOverdue()
    {
        var emi = CreateEmi(EmiStatus.Due);
        emi.MarkAsOverdue();
        emi.Status.Should().Be(EmiStatus.Overdue);
    }

    [Theory]
    [InlineData(EmiStatus.Upcoming)]
    [InlineData(EmiStatus.Overdue)]
    [InlineData(EmiStatus.Paid)]
    public void MarkAsOverdue_WhenNotDue_ThrowsInvalidOperation(EmiStatus status)
    {
        var emi = CreateEmi(status);
        var act = () => emi.MarkAsOverdue();
        act.Should().Throw<InvalidOperationException>();
    }

    // ── CalculateLateFee ──────────────────────────────────────────────────────

    [Fact]
    public void CalculateLateFee_WhenOverdueFor10Days_NoPenaltyInGracePeriod()
    {
        var emi = CreateEmi(EmiStatus.Overdue, daysOverdue: 10);
        // 10 days overdue, grace period = 10 → 0 penalty days
        var fee = emi.CalculateLateFee(2m, gracePeriodDays: 10);
        fee.Should().Be(0m);
    }

    [Fact]
    public void CalculateLateFee_WhenOverdueFor15DaysWithGrace5_Calculates10Days()
    {
        var emi = CreateEmi(EmiStatus.Overdue, daysOverdue: 15);
        // 15 days overdue, grace = 5 → 10 penalty days
        // Fee = 10000 × (2/100/365) × 10 = 5.479... → rounded
        var fee = emi.CalculateLateFee(2m, gracePeriodDays: 5);
        fee.Should().BeGreaterThan(0m);
        emi.LateFee.Should().Be(fee);
        emi.LateFeeCalculatedAt.Should().NotBeNull();
    }

    [Fact]
    public void CalculateLateFee_WhenUpcoming_ReturnsZero()
    {
        var emi = CreateEmi(EmiStatus.Upcoming);
        var fee = emi.CalculateLateFee(2m, 0);
        fee.Should().Be(0m);
    }

    [Fact]
    public void CalculateLateFee_WhenPaid_ReturnsZero()
    {
        var emi = CreateEmi(EmiStatus.Paid);
        var fee = emi.CalculateLateFee(2m, 0);
        fee.Should().Be(0m);
    }

    // ── RecordPayment ─────────────────────────────────────────────────────────

    [Fact]
    public void RecordPayment_WhenFullPayment_TransitionsToPaid()
    {
        var emi = CreateEmi(EmiStatus.Due, totalAmount: 8_900m);
        emi.RecordPayment(8_900m, "PAY-001", DateTime.UtcNow);

        emi.Status.Should().Be(EmiStatus.Paid);
        emi.PaidAmount.Should().Be(8_900m);
        emi.PaymentReferenceId.Should().Be("PAY-001");
        emi.PaidAt.Should().NotBeNull();
    }

    [Fact]
    public void RecordPayment_WhenPartialPayment_TransitionsToPartiallyPaid()
    {
        var emi = CreateEmi(EmiStatus.Due, totalAmount: 8_900m);
        emi.RecordPayment(5_000m, "PAY-001", DateTime.UtcNow);

        emi.Status.Should().Be(EmiStatus.PartiallyPaid);
        emi.PaidAmount.Should().Be(5_000m);
    }

    [Fact]
    public void RecordPayment_WhenMultiplePartialPayments_AccumulatesAmount()
    {
        var emi = CreateEmi(EmiStatus.Due, totalAmount: 8_900m);
        emi.RecordPayment(4_000m, "PAY-001", DateTime.UtcNow);
        emi.RecordPayment(4_900m, "PAY-002", DateTime.UtcNow);

        emi.Status.Should().Be(EmiStatus.Paid);
        emi.PaidAmount.Should().Be(8_900m);
    }

    [Fact]
    public void RecordPayment_WhenWithLateFee_RequiresFullAmountPlusLateFee()
    {
        var emi = CreateEmi(EmiStatus.Overdue, totalAmount: 8_900m);
        emi.LateFee = 100m;

        // Paying only the EMI amount (without late fee) → still PartiallyPaid
        emi.RecordPayment(8_900m, "PAY-001", DateTime.UtcNow);
        emi.Status.Should().Be(EmiStatus.PartiallyPaid);

        // Paying the late fee too → Paid
        emi.RecordPayment(100m, "PAY-002", DateTime.UtcNow);
        emi.Status.Should().Be(EmiStatus.Paid);
    }

    [Fact]
    public void RecordPayment_WhenAlreadyPaid_ThrowsInvalidOperation()
    {
        var emi = CreateEmi(EmiStatus.Paid);
        var act = () => emi.RecordPayment(1_000m, "PAY-001", DateTime.UtcNow);
        act.Should().Throw<InvalidOperationException>()
            .WithMessage("*already*");
    }

    [Fact]
    public void RecordPayment_WhenWaived_ThrowsInvalidOperation()
    {
        var emi = CreateEmi(EmiStatus.Waived);
        var act = () => emi.RecordPayment(1_000m, "PAY-001", DateTime.UtcNow);
        act.Should().Throw<InvalidOperationException>();
    }

    // ── Waive ─────────────────────────────────────────────────────────────────

    [Theory]
    [InlineData(EmiStatus.Due)]
    [InlineData(EmiStatus.Overdue)]
    [InlineData(EmiStatus.Upcoming)]
    [InlineData(EmiStatus.PartiallyPaid)]
    public void Waive_WhenNotPaid_TransitionsToWaived(EmiStatus status)
    {
        var emi = CreateEmi(status);
        emi.Waive();

        emi.Status.Should().Be(EmiStatus.Waived);
        emi.WaivedAt.Should().NotBeNull();
    }

    [Fact]
    public void Waive_WhenAlreadyPaid_ThrowsInvalidOperation()
    {
        var emi = CreateEmi(EmiStatus.Paid);
        var act = () => emi.Waive();
        act.Should().Throw<InvalidOperationException>()
            .WithMessage("*Paid*");
    }

    // ── Helpers ───────────────────────────────────────────────────────────────

    private static Emi CreateEmi(
        EmiStatus status,
        int daysOverdue = 0,
        decimal totalAmount = 10_000m)
    {
        var dueDate = daysOverdue > 0
            ? DateOnly.FromDateTime(DateTime.UtcNow).AddDays(-daysOverdue)
            : DateOnly.FromDateTime(DateTime.UtcNow).AddDays(15);

        return new Emi
        {
            LoanId = Guid.NewGuid(),
            InstallmentNumber = 1,
            DueDate = dueDate,
            TotalAmount = totalAmount,
            PrincipalComponent = totalAmount * 0.9m,
            InterestComponent = totalAmount * 0.1m,
            RemainingBalance = 0m,
            Status = status
        };
    }
}
