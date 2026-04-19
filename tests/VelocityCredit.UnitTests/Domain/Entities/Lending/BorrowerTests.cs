using VelocityCredit.Domain.Entities.Lending;
using VelocityCredit.Domain.Enums;
using VelocityCredit.UnitTests.TestHelpers.Builders;
using FluentAssertions;
using Xunit;

namespace VelocityCredit.UnitTests.Domain.Entities.Lending;

[Trait("Category", "Unit")]
[Trait("Feature", "Lending")]
[Trait("Entity", "Borrower")]
public class BorrowerTests
{
    // ── Construction ──────────────────────────────────────────────────────────

    [Fact]
    public void Borrower_WhenCreated_HasPendingKycStatus()
    {
        var borrower = new Borrower();
        borrower.KycStatus.Should().Be(KycStatus.Pending);
    }

    [Fact]
    public void Borrower_WhenCreated_HasDefaultId()
    {
        var borrower = new Borrower();
        borrower.Id.Should().NotBeEmpty();
    }

    [Fact]
    public void Borrower_WhenCreated_HasNullKycTimestamps()
    {
        var borrower = new Borrower();
        borrower.KycSubmittedAt.Should().BeNull();
        borrower.KycVerifiedAt.Should().BeNull();
        borrower.KycVerifiedBy.Should().BeNull();
        borrower.KycRejectionReason.Should().BeNull();
    }

    // ── GetAge ────────────────────────────────────────────────────────────────

    [Fact]
    public void GetAge_WhenBirthdayIsToday_ReturnsCorrectAge()
    {
        var today = DateOnly.FromDateTime(DateTime.UtcNow);
        var dob = today.AddYears(-30);

        var borrower = new BorrowerBuilder().WithDateOfBirth(dob).Build();

        // Exact birthday — age should be exactly 30
        borrower.GetAge().Should().Be(30);
    }

    [Fact]
    public void GetAge_WhenBirthdayIsYesterday_ReturnsCorrectAge()
    {
        var today = DateOnly.FromDateTime(DateTime.UtcNow);
        var dob = today.AddYears(-25).AddDays(-1);

        var borrower = new BorrowerBuilder().WithDateOfBirth(dob).Build();

        borrower.GetAge().Should().Be(25);
    }

    [Fact]
    public void GetAge_WhenBirthdayIsTomorrow_ReturnsAgeMinusOne()
    {
        var today = DateOnly.FromDateTime(DateTime.UtcNow);
        var dob = today.AddYears(-25).AddDays(1);

        var borrower = new BorrowerBuilder().WithDateOfBirth(dob).Build();

        // Birthday hasn't happened yet this year
        borrower.GetAge().Should().Be(24);
    }

    // ── CanApplyForLoan ───────────────────────────────────────────────────────

    [Fact]
    public void CanApplyForLoan_WhenKycVerified_ReturnsTrue()
    {
        var borrower = new BorrowerBuilder().WithKycStatus(KycStatus.Verified).Build();
        borrower.CanApplyForLoan().Should().BeTrue();
    }

    [Theory]
    [InlineData(KycStatus.Pending)]
    [InlineData(KycStatus.Submitted)]
    [InlineData(KycStatus.Rejected)]
    public void CanApplyForLoan_WhenKycNotVerified_ReturnsFalse(KycStatus status)
    {
        var borrower = new BorrowerBuilder().WithKycStatus(status).Build();
        borrower.CanApplyForLoan().Should().BeFalse();
    }

    // ── SubmitKyc ─────────────────────────────────────────────────────────────

    [Fact]
    public void SubmitKyc_WhenPending_TransitionsToSubmitted()
    {
        var borrower = new BorrowerBuilder().WithKycStatus(KycStatus.Pending).Build();
        borrower.SubmitKyc();

        borrower.KycStatus.Should().Be(KycStatus.Submitted);
        borrower.KycSubmittedAt.Should().NotBeNull();
        borrower.KycSubmittedAt!.Value.Should().BeCloseTo(DateTime.UtcNow, TimeSpan.FromSeconds(5));
    }

    [Fact]
    public void SubmitKyc_WhenRejected_AllowsResubmission()
    {
        // Rejected borrowers CAN re-submit (Rejected → Submitted per spec)
        var borrower = new BorrowerBuilder().WithKycStatus(KycStatus.Rejected).Build();
        borrower.SubmitKyc();

        borrower.KycStatus.Should().Be(KycStatus.Submitted);
        borrower.KycRejectionReason.Should().BeNull("rejection reason should be cleared on resubmission");
    }

    [Theory]
    [InlineData(KycStatus.Verified)]
    [InlineData(KycStatus.Submitted)]
    public void SubmitKyc_WhenVerifiedOrAlreadySubmitted_ThrowsInvalidOperation(KycStatus status)
    {
        var borrower = new BorrowerBuilder().WithKycStatus(status).Build();
        var act = () => borrower.SubmitKyc();
        act.Should().Throw<InvalidOperationException>();
    }

    // ── VerifyKyc ─────────────────────────────────────────────────────────────

    [Fact]
    public void VerifyKyc_WhenSubmitted_TransitionsToVerified()
    {
        var borrower = new BorrowerBuilder().WithKycStatus(KycStatus.Submitted).Build();
        borrower.VerifyKyc("admin-001");

        borrower.KycStatus.Should().Be(KycStatus.Verified);
        borrower.KycVerifiedAt.Should().NotBeNull();
        borrower.KycVerifiedBy.Should().Be("admin-001");
        borrower.KycRejectionReason.Should().BeNull();
    }

    [Theory]
    [InlineData(KycStatus.Pending)]
    [InlineData(KycStatus.Verified)]
    [InlineData(KycStatus.Rejected)]
    public void VerifyKyc_WhenNotSubmitted_ThrowsInvalidOperation(KycStatus status)
    {
        var borrower = new BorrowerBuilder().WithKycStatus(status).Build();
        var act = () => borrower.VerifyKyc("admin-001");
        act.Should().Throw<InvalidOperationException>();
    }

    // ── RejectKyc ─────────────────────────────────────────────────────────────

    [Fact]
    public void RejectKyc_WhenSubmitted_TransitionsToRejected()
    {
        var borrower = new BorrowerBuilder().WithKycStatus(KycStatus.Submitted).Build();
        borrower.RejectKyc("admin-001", "Documents unclear");

        borrower.KycStatus.Should().Be(KycStatus.Rejected);
        borrower.KycRejectionReason.Should().Be("Documents unclear");
        borrower.KycVerifiedBy.Should().Be("admin-001");
    }

    [Theory]
    [InlineData(KycStatus.Pending)]
    [InlineData(KycStatus.Verified)]
    [InlineData(KycStatus.Rejected)]
    public void RejectKyc_WhenNotSubmitted_ThrowsInvalidOperation(KycStatus status)
    {
        var borrower = new BorrowerBuilder().WithKycStatus(status).Build();
        var act = () => borrower.RejectKyc("admin-001", "reason");
        act.Should().Throw<InvalidOperationException>();
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public void RejectKyc_WithBlankReason_ThrowsArgumentException(string blankReason)
    {
        var borrower = new BorrowerBuilder().WithKycStatus(KycStatus.Submitted).Build();
        var act = () => borrower.RejectKyc("admin-001", blankReason);
        act.Should().Throw<ArgumentException>();
    }

    // ── DTI sanity (domain data, not a method — validates builder defaults) ───

    [Theory]
    [InlineData(60_000, 5_000, 10_000, 0.25)]   // (5000+10000)/60000
    [InlineData(50_000, 0, 25_000, 0.50)]
    [InlineData(30_000, 0, 0, 0.00)]
    public void DtiRatio_CanBeCalculatedFromBorrowerData(
        decimal income, decimal existingEmi, decimal newEmi, decimal expectedDti)
    {
        var borrower = new BorrowerBuilder()
            .WithMonthlyIncome(income)
            .WithExistingEmi(existingEmi)
            .Build();

        var dti = income == 0 ? 0m : (borrower.ExistingEmiAmount + newEmi) / borrower.MonthlyIncome;
        dti.Should().BeApproximately(expectedDti, 0.001m);
    }

    // ── ApplyBureauScore ──────────────────────────────────────────────────────

    [Fact]
    public void ApplyBureauScore_WithValidInputs_SetsAllProvenanceFields()
    {
        var borrower = new BorrowerBuilder().Build();
        var checkedAt = new DateTime(2026, 4, 15, 10, 30, 0, DateTimeKind.Utc);

        borrower.ApplyBureauScore(
            score: 756,
            source: BureauScoreSource.Mock,
            checkedAtUtc: checkedAt,
            validity: TimeSpan.FromDays(90),
            providerReference: "MOCK-abc123");

        borrower.CibilScore.Should().Be(756);
        borrower.CibilScoreSource.Should().Be(BureauScoreSource.Mock);
        borrower.CibilScoreCheckedAtUtc.Should().Be(checkedAt);
        borrower.CibilScoreExpiresAtUtc.Should().Be(checkedAt.AddDays(90));
        borrower.CibilScoreProviderReference.Should().Be("MOCK-abc123");
    }

    [Theory]
    [InlineData(299)]
    [InlineData(901)]
    [InlineData(0)]
    [InlineData(-1)]
    public void ApplyBureauScore_WithOutOfBandScore_Throws(int score)
    {
        var borrower = new BorrowerBuilder().Build();

        var act = () => borrower.ApplyBureauScore(
            score,
            BureauScoreSource.Bureau,
            DateTime.UtcNow,
            TimeSpan.FromDays(90),
            providerReference: null);

        act.Should().Throw<ArgumentOutOfRangeException>();
    }

    [Fact]
    public void ApplyBureauScore_WithNonPositiveValidity_Throws()
    {
        var borrower = new BorrowerBuilder().Build();

        var act = () => borrower.ApplyBureauScore(
            700, BureauScoreSource.Bureau, DateTime.UtcNow,
            TimeSpan.Zero, providerReference: null);

        act.Should().Throw<ArgumentException>();
    }

    [Fact]
    public void ApplyBureauScore_WithLocalDateTime_NormalisesToUtc()
    {
        var borrower = new BorrowerBuilder().Build();
        var localTime = DateTime.SpecifyKind(
            new DateTime(2026, 4, 15, 10, 30, 0), DateTimeKind.Local);

        borrower.ApplyBureauScore(
            700, BureauScoreSource.Bureau, localTime,
            TimeSpan.FromDays(90), providerReference: null);

        borrower.CibilScoreCheckedAtUtc!.Value.Kind.Should().Be(DateTimeKind.Utc);
    }

    [Theory]
    [InlineData(300)]  // lower boundary
    [InlineData(900)]  // upper boundary
    public void ApplyBureauScore_AtBoundaries_Succeeds(int score)
    {
        var borrower = new BorrowerBuilder().Build();

        borrower.ApplyBureauScore(
            score, BureauScoreSource.Bureau, DateTime.UtcNow,
            TimeSpan.FromDays(90), providerReference: null);

        borrower.CibilScore.Should().Be(score);
    }

    // ── HasValidBureauScore ───────────────────────────────────────────────────

    [Fact]
    public void HasValidBureauScore_WhenNoScore_ReturnsFalse()
    {
        new BorrowerBuilder().Build().HasValidBureauScore().Should().BeFalse();
    }

    [Fact]
    public void HasValidBureauScore_WhenExpired_ReturnsFalse()
    {
        var borrower = new BorrowerBuilder().Build();
        var past = DateTime.UtcNow.AddDays(-100);
        borrower.ApplyBureauScore(
            700, BureauScoreSource.Bureau, past,
            TimeSpan.FromDays(90), providerReference: null);

        borrower.HasValidBureauScore().Should().BeFalse();
    }

    [Fact]
    public void HasValidBureauScore_WhenWithinWindow_ReturnsTrue()
    {
        var borrower = new BorrowerBuilder().Build();
        borrower.ApplyBureauScore(
            700, BureauScoreSource.Bureau, DateTime.UtcNow.AddDays(-1),
            TimeSpan.FromDays(90), providerReference: null);

        borrower.HasValidBureauScore().Should().BeTrue();
    }
}
