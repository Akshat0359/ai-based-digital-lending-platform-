using VelocityCredit.Domain.Entities.Payments;
using VelocityCredit.Domain.Enums;
using FluentAssertions;
using Xunit;

namespace VelocityCredit.UnitTests.Domain.Entities.Payments;

[Trait("Category", "Unit")]
[Trait("Feature", "Payments")]
[Trait("Entity", "AutoDebitMandate")]
public class AutoDebitMandateTests
{
    // ── Authenticate ──────────────────────────────────────────────────────────

    [Fact]
    public void Authenticate_WhenCreated_TransitionsToAuthenticated()
    {
        var mandate = CreateMandate(MandateStatus.Created);
        var authAt = DateTime.UtcNow;

        mandate.Authenticate("sub_123", "cust_456", "emandate", "1234", authAt);

        mandate.Status.Should().Be(MandateStatus.Authenticated);
        mandate.RazorpaySubscriptionId.Should().Be("sub_123");
        mandate.RazorpayCustomerId.Should().Be("cust_456");
        mandate.AuthType.Should().Be("emandate");
        mandate.BankAccountLast4.Should().Be("1234");
        mandate.AuthenticatedAt.Should().Be(authAt);
    }

    [Theory]
    [InlineData(MandateStatus.Authenticated)]
    [InlineData(MandateStatus.Active)]
    [InlineData(MandateStatus.Cancelled)]
    public void Authenticate_WhenNotCreated_ThrowsInvalidOperation(MandateStatus status)
    {
        var mandate = CreateMandate(status);
        var act = () => mandate.Authenticate("sub_123", "cust_456", "emandate", null, DateTime.UtcNow);
        act.Should().Throw<InvalidOperationException>();
    }

    [Fact]
    public void Authenticate_WithNullSubscriptionId_ThrowsArgumentException()
    {
        var mandate = CreateMandate(MandateStatus.Created);
        var act = () => mandate.Authenticate(null!, "cust", "emandate", null, DateTime.UtcNow);
        act.Should().Throw<ArgumentException>();
    }

    // ── Activate ──────────────────────────────────────────────────────────────

    [Fact]
    public void Activate_WhenAuthenticated_TransitionsToActive()
    {
        var mandate = CreateMandate(MandateStatus.Authenticated);
        var activatedAt = DateTime.UtcNow;
        var nextDebit = DateOnly.FromDateTime(DateTime.UtcNow).AddDays(30);

        mandate.Activate(activatedAt, nextDebit);

        mandate.Status.Should().Be(MandateStatus.Active);
        mandate.ActivatedAt.Should().Be(activatedAt);
        mandate.NextDebitDate.Should().Be(nextDebit);
    }

    [Theory]
    [InlineData(MandateStatus.Created)]
    [InlineData(MandateStatus.Active)]
    [InlineData(MandateStatus.Paused)]
    public void Activate_WhenNotAuthenticated_ThrowsInvalidOperation(MandateStatus status)
    {
        var mandate = CreateMandate(status);
        var act = () => mandate.Activate(DateTime.UtcNow, DateOnly.FromDateTime(DateTime.UtcNow));
        act.Should().Throw<InvalidOperationException>();
    }

    // ── Pause ─────────────────────────────────────────────────────────────────

    [Fact]
    public void Pause_WhenActive_TransitionsToPaused()
    {
        var mandate = CreateMandate(MandateStatus.Active);
        mandate.Pause();
        mandate.Status.Should().Be(MandateStatus.Paused);
    }

    [Theory]
    [InlineData(MandateStatus.Created)]
    [InlineData(MandateStatus.Paused)]
    [InlineData(MandateStatus.Cancelled)]
    public void Pause_WhenNotActive_ThrowsInvalidOperation(MandateStatus status)
    {
        var mandate = CreateMandate(status);
        var act = () => mandate.Pause();
        act.Should().Throw<InvalidOperationException>();
    }

    // ── Resume ────────────────────────────────────────────────────────────────

    [Fact]
    public void Resume_WhenPaused_TransitionsToActive()
    {
        var mandate = CreateMandate(MandateStatus.Paused);
        var nextDebit = DateOnly.FromDateTime(DateTime.UtcNow).AddDays(30);

        mandate.Resume(nextDebit);

        mandate.Status.Should().Be(MandateStatus.Active);
        mandate.NextDebitDate.Should().Be(nextDebit);
    }

    [Theory]
    [InlineData(MandateStatus.Active)]
    [InlineData(MandateStatus.Cancelled)]
    public void Resume_WhenNotPaused_ThrowsInvalidOperation(MandateStatus status)
    {
        var mandate = CreateMandate(status);
        var act = () => mandate.Resume(DateOnly.FromDateTime(DateTime.UtcNow));
        act.Should().Throw<InvalidOperationException>();
    }

    // ── Cancel ────────────────────────────────────────────────────────────────

    [Theory]
    [InlineData(MandateStatus.Created)]
    [InlineData(MandateStatus.Authenticated)]
    [InlineData(MandateStatus.Active)]
    [InlineData(MandateStatus.Paused)]
    public void Cancel_WhenNotTerminal_TransitionsToCancelled(MandateStatus status)
    {
        var mandate = CreateMandate(status);
        var cancelledAt = DateTime.UtcNow;

        mandate.Cancel("Loan closed", cancelledAt);

        mandate.Status.Should().Be(MandateStatus.Cancelled);
        mandate.CancellationReason.Should().Be("Loan closed");
        mandate.CancelledAt.Should().Be(cancelledAt);
    }

    [Theory]
    [InlineData(MandateStatus.Cancelled)]
    [InlineData(MandateStatus.Expired)]
    public void Cancel_WhenAlreadyTerminal_ThrowsInvalidOperation(MandateStatus status)
    {
        var mandate = CreateMandate(status);
        var act = () => mandate.Cancel("reason", DateTime.UtcNow);
        act.Should().Throw<InvalidOperationException>();
    }

    // ── Expire ────────────────────────────────────────────────────────────────

    [Theory]
    [InlineData(MandateStatus.Active)]
    [InlineData(MandateStatus.Paused)]
    public void Expire_WhenActiveOrPaused_TransitionsToExpired(MandateStatus status)
    {
        var mandate = CreateMandate(status);
        mandate.Expire();
        mandate.Status.Should().Be(MandateStatus.Expired);
    }

    [Theory]
    [InlineData(MandateStatus.Created)]
    [InlineData(MandateStatus.Authenticated)]
    [InlineData(MandateStatus.Cancelled)]
    [InlineData(MandateStatus.Expired)]
    public void Expire_WhenNotActiveOrPaused_ThrowsInvalidOperation(MandateStatus status)
    {
        var mandate = CreateMandate(status);
        var act = () => mandate.Expire();
        act.Should().Throw<InvalidOperationException>();
    }

    // ── Constructor Defaults ──────────────────────────────────────────────────

    [Fact]
    public void NewMandate_HasDefaultValues()
    {
        var mandate = new AutoDebitMandate();
        mandate.Status.Should().Be(MandateStatus.Created);
        mandate.Frequency.Should().Be("monthly");
    }

    // ── Helpers ───────────────────────────────────────────────────────────────

    private static AutoDebitMandate CreateMandate(
        MandateStatus status = MandateStatus.Created)
    {
        return new AutoDebitMandate
        {
            LoanId = Guid.NewGuid(),
            BorrowerId = Guid.NewGuid(),
            MaxAmount = 10_000m,
            Status = status,
        };
    }
}
