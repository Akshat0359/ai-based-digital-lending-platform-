using VelocityCredit.Domain.Entities.Admin;
using VelocityCredit.Domain.Enums;
using FluentAssertions;
using Xunit;

namespace VelocityCredit.UnitTests.Domain.Entities.Admin;

[Trait("Category", "Unit")]
[Trait("Feature", "Reconciliation")]
[Trait("Entity", "ReconciliationItem")]
public class ReconciliationItemTests
{
    private readonly Guid _reportId = Guid.NewGuid();
    private readonly Guid _paymentId = Guid.NewGuid();

    // ── CreateMatched ─────────────────────────────────────────────────────────

    [Fact]
    public void CreateMatched_WithinTolerance_ReturnsMatchedStatus()
    {
        var item = ReconciliationItem.CreateMatched(
            _reportId, _paymentId, "pay_abc123", "settle_xyz",
            dbAmount: 10_000m, razorpayAmount: 10_000.50m,
            fee: 200m, tax: 36m,
            "VCP-20260301-00001", "VCL-20260301-00001", "John Doe");

        item.MatchStatus.Should().Be(ReconciliationMatchStatus.Matched);
        item.ReportId.Should().Be(_reportId);
        item.PaymentId.Should().Be(_paymentId);
        item.RazorpayPaymentId.Should().Be("pay_abc123");
        item.ExpectedAmount.Should().Be(10_000m);
        item.ActualAmount.Should().Be(10_000.50m);
        item.Difference.Should().Be(0.50m);
        item.PaymentNumber.Should().Be("VCP-20260301-00001");
        item.LoanNumber.Should().Be("VCL-20260301-00001");
        item.BorrowerName.Should().Be("John Doe");
        item.RazorpayFee.Should().Be(200m);
        item.RazorpayTax.Should().Be(36m);
        item.Resolution.Should().Be(ReconciliationResolution.Pending);
    }

    [Fact]
    public void CreateMatched_BeyondTolerance_ReturnsAmountMismatchStatus()
    {
        var item = ReconciliationItem.CreateMatched(
            _reportId, _paymentId, "pay_abc123", "settle_xyz",
            dbAmount: 10_000m, razorpayAmount: 10_002m,
            fee: null, tax: null,
            null, null, null);

        item.MatchStatus.Should().Be(ReconciliationMatchStatus.AmountMismatch);
        item.Difference.Should().Be(2.00m);
    }

    [Fact]
    public void CreateMatched_ExactBoundary_ReturnsMatchedStatus()
    {
        // Exactly ₹1.00 difference = still within tolerance
        var item = ReconciliationItem.CreateMatched(
            _reportId, _paymentId, "pay_abc123", "settle_xyz",
            dbAmount: 10_000m, razorpayAmount: 10_001m,
            fee: null, tax: null,
            null, null, null);

        item.MatchStatus.Should().Be(ReconciliationMatchStatus.Matched);
    }

    // ── CreateUnmatchedInRazorpay ─────────────────────────────────────────────

    [Fact]
    public void CreateUnmatchedInRazorpay_SetsCorrectProperties()
    {
        var item = ReconciliationItem.CreateUnmatchedInRazorpay(
            _reportId, "pay_ghost123", "settle_xyz",
            amount: 5_000m, fee: 100m, tax: 18m);

        item.MatchStatus.Should().Be(ReconciliationMatchStatus.UnmatchedInRazorpay);
        item.PaymentId.Should().BeNull();
        item.RazorpayPaymentId.Should().Be("pay_ghost123");
        item.ExpectedAmount.Should().Be(0m);
        item.ActualAmount.Should().Be(5_000m);
        item.Difference.Should().Be(5_000m);
    }

    // ── CreateMissingInRazorpay ───────────────────────────────────────────────

    [Fact]
    public void CreateMissingInRazorpay_SetsCorrectProperties()
    {
        var item = ReconciliationItem.CreateMissingInRazorpay(
            _reportId, _paymentId, dbAmount: 8_000m,
            "VCP-20260301-00002", "VCL-20260301-00001", "Jane Doe");

        item.MatchStatus.Should().Be(ReconciliationMatchStatus.MissingInRazorpay);
        item.RazorpayPaymentId.Should().BeNull();
        item.PaymentId.Should().Be(_paymentId);
        item.ExpectedAmount.Should().Be(8_000m);
        item.ActualAmount.Should().Be(0m);
        item.Difference.Should().Be(-8_000m);
    }

    // ── Resolve ───────────────────────────────────────────────────────────────

    [Fact]
    public void Resolve_ManuallyVerified_WithoutNotes_Succeeds()
    {
        var item = ReconciliationItem.CreateMatched(
            _reportId, _paymentId, "pay_abc", null,
            10_000m, 10_001m, null, null, null, null, null);
        var resolvedBy = Guid.NewGuid();

        item.Resolve(ReconciliationResolution.ManuallyVerified, resolvedBy, null);

        item.Resolution.Should().Be(ReconciliationResolution.ManuallyVerified);
        item.ResolvedBy.Should().Be(resolvedBy);
        item.ResolvedAt.Should().NotBeNull();
    }

    [Theory]
    [InlineData(ReconciliationResolution.Ignored)]
    [InlineData(ReconciliationResolution.Escalated)]
    [InlineData(ReconciliationResolution.RefundInitiated)]
    public void Resolve_NonManuallyVerified_WithoutNotes_ThrowsArgumentException(
        ReconciliationResolution resolution)
    {
        var item = ReconciliationItem.CreateUnmatchedInRazorpay(
            _reportId, "pay_abc", null, 5_000m, null, null);

        var act = () => item.Resolve(resolution, Guid.NewGuid(), null);
        act.Should().Throw<ArgumentException>().WithParameterName("notes");
    }

    [Fact]
    public void Resolve_NonManuallyVerified_WithNotes_Succeeds()
    {
        var item = ReconciliationItem.CreateUnmatchedInRazorpay(
            _reportId, "pay_abc", null, 5_000m, null, null);

        item.Resolve(ReconciliationResolution.Escalated, Guid.NewGuid(),
            "Sent to finance team for investigation");

        item.Resolution.Should().Be(ReconciliationResolution.Escalated);
    }

    [Fact]
    public void Resolve_WhenAlreadyResolved_ThrowsInvalidOperation()
    {
        var item = ReconciliationItem.CreateMatched(
            _reportId, _paymentId, "pay_abc", null,
            10_000m, 10_001m, null, null, null, null, null);

        item.Resolve(ReconciliationResolution.ManuallyVerified, Guid.NewGuid(), null);

        var act = () => item.Resolve(
            ReconciliationResolution.Escalated, Guid.NewGuid(), "reason");
        act.Should().Throw<InvalidOperationException>()
            .WithMessage("*already resolved*");
    }

    [Fact]
    public void Resolve_WithPendingResolution_ThrowsArgumentException()
    {
        var item = ReconciliationItem.CreateUnmatchedInRazorpay(
            _reportId, "pay_abc", null, 5_000m, null, null);

        var act = () => item.Resolve(
            ReconciliationResolution.Pending, Guid.NewGuid(), "notes");
        act.Should().Throw<ArgumentException>()
            .WithParameterName("resolution");
    }

    [Fact]
    public void Resolve_WithEmptyResolvedBy_ThrowsArgumentException()
    {
        var item = ReconciliationItem.CreateUnmatchedInRazorpay(
            _reportId, "pay_abc", null, 5_000m, null, null);

        var act = () => item.Resolve(
            ReconciliationResolution.Escalated, Guid.Empty, "notes");
        act.Should().Throw<ArgumentException>()
            .WithParameterName("resolvedBy");
    }
}
