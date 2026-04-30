using VelocityCredit.Domain.Entities.Admin;
using VelocityCredit.Domain.Enums;
using FluentAssertions;
using Xunit;

namespace VelocityCredit.UnitTests.Domain.Entities.Admin;

[Trait("Category", "Unit")]
[Trait("Feature", "Razorpay")]
[Trait("Entity", "MerchantFundingLedger")]
public class MerchantFundingLedgerTests
{
    // ── RecordTopUp ───────────────────────────────────────────────────────────

    [Fact]
    public void RecordTopUp_BuildsPositiveSignedRow()
    {
        var l = MerchantFundingLedger.RecordTopUp(
            DateTime.UtcNow, 1_000_000m,
            MerchantFundingLedger.SourceBankStatementImport,
            "UTR123", balanceAfter: 5_000_000m, notes: "Q1 top-up");

        l.Direction.Should().Be(FundingDirection.TopUp);
        l.Amount.Should().Be(1_000_000m);
        l.SignedAmount.Should().Be(1_000_000m);
        l.Source.Should().Be(MerchantFundingLedger.SourceBankStatementImport);
        l.ReferenceId.Should().Be("UTR123");
        l.BalanceAfter.Should().Be(5_000_000m);
        l.Notes.Should().Be("Q1 top-up");
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    public void RecordTopUp_WithNonPositiveAmount_Throws(decimal amount)
    {
        var act = () => MerchantFundingLedger.RecordTopUp(
            DateTime.UtcNow, amount, MerchantFundingLedger.SourceBankStatementImport, null, null);
        act.Should().Throw<ArgumentOutOfRangeException>();
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    public void RecordTopUp_WithBlankSource_Throws(string? source)
    {
        var act = () => MerchantFundingLedger.RecordTopUp(
            DateTime.UtcNow, 1m, source!, null, null);
        act.Should().Throw<ArgumentException>();
    }

    // ── RecordDisbursement ────────────────────────────────────────────────────

    [Fact]
    public void RecordDisbursement_BuildsNegativeSignedRow()
    {
        var transferId = Guid.NewGuid();
        var l = MerchantFundingLedger.RecordDisbursement(
            DateTime.UtcNow, 50_000m, transferId,
            MerchantFundingLedger.SourceRazorpayBalanceApi,
            "UTR456", balanceAfter: 4_950_000m);

        l.Direction.Should().Be(FundingDirection.Disbursement);
        l.Amount.Should().Be(50_000m);
        l.SignedAmount.Should().Be(-50_000m);
        l.RelatedDisbursementTransferId.Should().Be(transferId);
        l.BalanceAfter.Should().Be(4_950_000m);
    }

    [Fact]
    public void RecordDisbursement_WithEmptyTransferId_Throws()
    {
        var act = () => MerchantFundingLedger.RecordDisbursement(
            DateTime.UtcNow, 1m, Guid.Empty,
            MerchantFundingLedger.SourceRazorpayBalanceApi, null, null);
        act.Should().Throw<ArgumentException>();
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    public void RecordDisbursement_WithNonPositiveAmount_Throws(decimal amount)
    {
        var act = () => MerchantFundingLedger.RecordDisbursement(
            DateTime.UtcNow, amount, Guid.NewGuid(),
            MerchantFundingLedger.SourceRazorpayBalanceApi, null, null);
        act.Should().Throw<ArgumentOutOfRangeException>();
    }

    // ── RecordAdjustment ──────────────────────────────────────────────────────

    [Fact]
    public void RecordAdjustment_PositiveSignedAmount_PreservesSign()
    {
        var admin = Guid.NewGuid();
        var l = MerchantFundingLedger.RecordAdjustment(
            DateTime.UtcNow, 250m, admin, "stale-correction");

        l.Direction.Should().Be(FundingDirection.Adjustment);
        l.Amount.Should().Be(250m);
        l.SignedAmount.Should().Be(250m);
        l.Source.Should().Be(MerchantFundingLedger.SourceManualAdjustment);
        l.CreatedBy.Should().Be(admin.ToString());
    }

    [Fact]
    public void RecordAdjustment_NegativeSignedAmount_PreservesSignAndStoresMagnitude()
    {
        var l = MerchantFundingLedger.RecordAdjustment(
            DateTime.UtcNow, -250m, Guid.NewGuid(), "claw-back");

        l.Amount.Should().Be(250m);
        l.SignedAmount.Should().Be(-250m);
    }

    [Fact]
    public void RecordAdjustment_WithZeroAmount_Throws()
    {
        var act = () => MerchantFundingLedger.RecordAdjustment(
            DateTime.UtcNow, 0m, Guid.NewGuid(), "x");
        act.Should().Throw<ArgumentOutOfRangeException>();
    }

    [Fact]
    public void RecordAdjustment_WithEmptyAdminId_Throws()
    {
        var act = () => MerchantFundingLedger.RecordAdjustment(
            DateTime.UtcNow, 1m, Guid.Empty, "x");
        act.Should().Throw<ArgumentException>();
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void RecordAdjustment_WithBlankNotes_Throws(string? notes)
    {
        var act = () => MerchantFundingLedger.RecordAdjustment(
            DateTime.UtcNow, 1m, Guid.NewGuid(), notes!);
        act.Should().Throw<ArgumentException>();
    }
}
