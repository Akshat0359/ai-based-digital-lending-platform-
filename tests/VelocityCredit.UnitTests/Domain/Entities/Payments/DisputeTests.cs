using VelocityCredit.Domain.Entities.Payments;
using VelocityCredit.Domain.Enums;
using FluentAssertions;
using Xunit;

namespace VelocityCredit.UnitTests.Domain.Entities.Payments;

[Trait("Category", "Unit")]
[Trait("Feature", "Payments")]
[Trait("Entity", "Dispute")]
public class DisputeTests
{
    // ── Open ──────────────────────────────────────────────────────────────────

    [Fact]
    public void Open_WithValidArgs_ReturnsDisputeInOpenStatus()
    {
        var paymentId = Guid.NewGuid();
        var raisedAt = DateTime.UtcNow;
        var respondBy = raisedAt.AddDays(7);

        var d = Dispute.Open(paymentId, "disp_abc", 500m, "INR", "fraud", raisedAt, respondBy);

        d.Status.Should().Be(DisputeStatus.Open);
        d.PaymentId.Should().Be(paymentId);
        d.RazorpayDisputeId.Should().Be("disp_abc");
        d.Amount.Should().Be(500m);
        d.Currency.Should().Be("INR");
        d.Reason.Should().Be("fraud");
        d.RaisedAt.Should().Be(raisedAt);
        d.RespondBy.Should().Be(respondBy);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-100)]
    public void Open_WithNonPositiveAmount_Throws(decimal amount)
    {
        var act = () => Dispute.Open(
            Guid.NewGuid(), "disp_x", amount, "INR", "fraud", DateTime.UtcNow);
        act.Should().Throw<ArgumentOutOfRangeException>();
    }

    [Fact]
    public void Open_WithEmptyPaymentId_Throws()
    {
        var act = () => Dispute.Open(
            Guid.Empty, "disp_x", 1m, "INR", "fraud", DateTime.UtcNow);
        act.Should().Throw<ArgumentException>();
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    public void Open_WithBlankRazorpayId_Throws(string? id)
    {
        var act = () => Dispute.Open(
            Guid.NewGuid(), id!, 1m, "INR", "fraud", DateTime.UtcNow);
        act.Should().Throw<ArgumentException>();
    }

    // ── SubmitEvidence ────────────────────────────────────────────────────────

    [Fact]
    public void SubmitEvidence_FromOpen_TransitionsToUnderReviewAndStoresEvidence()
    {
        var d = Dispute.Open(Guid.NewGuid(), "disp_x", 1m, "INR", "fraud", DateTime.UtcNow);
        var docId = Guid.NewGuid();
        var submittedAt = DateTime.UtcNow;

        d.SubmitEvidence(docId, submittedAt);

        d.Status.Should().Be(DisputeStatus.UnderReview);
        d.EvidenceDocumentId.Should().Be(docId);
        d.EvidenceSubmittedAt.Should().Be(submittedAt);
    }

    [Theory]
    [InlineData(DisputeStatus.UnderReview)]
    [InlineData(DisputeStatus.Won)]
    [InlineData(DisputeStatus.Lost)]
    [InlineData(DisputeStatus.Closed)]
    public void SubmitEvidence_FromAnyOtherStatus_Throws(DisputeStatus status)
    {
        var d = NewDispute();
        d.Status = status;
        var act = () => d.SubmitEvidence(Guid.NewGuid(), DateTime.UtcNow);
        act.Should().Throw<InvalidOperationException>();
    }

    [Fact]
    public void SubmitEvidence_WithEmptyDocId_Throws()
    {
        var d = NewDispute();
        var act = () => d.SubmitEvidence(Guid.Empty, DateTime.UtcNow);
        act.Should().Throw<ArgumentException>();
    }

    // ── MarkWon / MarkLost ────────────────────────────────────────────────────

    [Fact]
    public void MarkWon_FromUnderReview_Transitions()
    {
        var d = ReviewedDispute();
        var resolvedAt = DateTime.UtcNow;
        d.MarkWon("good evidence", resolvedAt);

        d.Status.Should().Be(DisputeStatus.Won);
        d.Resolution.Should().Be("good evidence");
        d.ResolvedAt.Should().Be(resolvedAt);
    }

    [Fact]
    public void MarkLost_FromUnderReview_Transitions()
    {
        var d = ReviewedDispute();
        d.MarkLost("insufficient evidence", DateTime.UtcNow);
        d.Status.Should().Be(DisputeStatus.Lost);
    }

    [Theory]
    [InlineData(DisputeStatus.Won)]
    [InlineData(DisputeStatus.Lost)]
    [InlineData(DisputeStatus.Closed)]
    public void MarkWon_FromInvalidStatus_Throws(DisputeStatus status)
    {
        var d = NewDispute();
        d.Status = status;
        var act = () => d.MarkWon("x", DateTime.UtcNow);
        act.Should().Throw<InvalidOperationException>();
    }

    [Theory]
    [InlineData(DisputeStatus.Open)]
    [InlineData(DisputeStatus.UnderReview)]
    public void MarkWon_FromOpenOrUnderReview_Transitions(DisputeStatus status)
    {
        var d = NewDispute();
        d.Status = status;
        d.MarkWon("issuer accepted", DateTime.UtcNow);
        d.Status.Should().Be(DisputeStatus.Won);
    }

    [Theory]
    [InlineData(DisputeStatus.Won)]
    [InlineData(DisputeStatus.Lost)]
    [InlineData(DisputeStatus.Closed)]
    public void MarkLost_FromInvalidStatus_Throws(DisputeStatus status)
    {
        var d = NewDispute();
        d.Status = status;
        var act = () => d.MarkLost("x", DateTime.UtcNow);
        act.Should().Throw<InvalidOperationException>();
    }

    [Theory]
    [InlineData(DisputeStatus.Open)]
    [InlineData(DisputeStatus.UnderReview)]
    public void MarkLost_FromOpenOrUnderReview_Transitions(DisputeStatus status)
    {
        var d = NewDispute();
        d.Status = status;
        d.MarkLost("chargeback upheld", DateTime.UtcNow);
        d.Status.Should().Be(DisputeStatus.Lost);
    }

    // ── Close ─────────────────────────────────────────────────────────────────

    [Fact]
    public void Close_FromOpen_Transitions()
    {
        var d = NewDispute();
        d.Close("withdrawn", DateTime.UtcNow);
        d.Status.Should().Be(DisputeStatus.Closed);
    }

    [Fact]
    public void Close_FromUnderReview_Transitions()
    {
        var d = ReviewedDispute();
        d.Close("withdrawn", DateTime.UtcNow);
        d.Status.Should().Be(DisputeStatus.Closed);
    }

    [Fact]
    public void Close_Idempotent()
    {
        var d = NewDispute();
        d.Close("x", DateTime.UtcNow);
        var act = () => d.Close("y", DateTime.UtcNow);
        act.Should().NotThrow();
        d.Status.Should().Be(DisputeStatus.Closed);
    }

    [Theory]
    [InlineData(DisputeStatus.Won)]
    [InlineData(DisputeStatus.Lost)]
    public void Close_FromResolvedStatus_Throws(DisputeStatus status)
    {
        var d = NewDispute();
        d.Status = status;
        var act = () => d.Close("x", DateTime.UtcNow);
        act.Should().Throw<InvalidOperationException>();
    }

    // ── Helpers ───────────────────────────────────────────────────────────────

    private static Dispute NewDispute() =>
        Dispute.Open(Guid.NewGuid(), "disp_x", 100m, "INR", "fraud", DateTime.UtcNow);

    private static Dispute ReviewedDispute()
    {
        var d = NewDispute();
        d.SubmitEvidence(Guid.NewGuid(), DateTime.UtcNow);
        return d;
    }
}
