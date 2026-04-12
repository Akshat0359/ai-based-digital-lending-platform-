using VelocityCredit.Domain.Entities.Lending;
using VelocityCredit.Domain.Enums;
using VelocityCredit.UnitTests.TestHelpers.Builders;
using FluentAssertions;
using Xunit;

namespace VelocityCredit.UnitTests.Domain.Entities.Lending;

[Trait("Category", "Unit")]
[Trait("Feature", "Lending")]
[Trait("Entity", "LoanProduct")]
public class LoanProductTests
{
    // ── ValidateAmount ────────────────────────────────────────────────────────

    [Theory]
    [InlineData(10_000, true)]      // exactly min
    [InlineData(500_000, true)]     // exactly max
    [InlineData(250_000, true)]     // in range
    [InlineData(9_999, false)]      // below min
    [InlineData(500_001, false)]    // above max
    public void ValidateAmount_ReturnsExpectedResult(decimal amount, bool expected)
    {
        var product = new LoanProductBuilder()
            .WithAmountRange(10_000m, 500_000m)
            .Build();

        product.ValidateAmount(amount).Should().Be(expected);
    }

    // ── ValidateTenure ────────────────────────────────────────────────────────

    [Theory]
    [InlineData(3, true)]       // exactly min
    [InlineData(60, true)]      // exactly max
    [InlineData(24, true)]      // in range
    [InlineData(2, false)]      // below min
    [InlineData(61, false)]     // above max
    public void ValidateTenure_ReturnsExpectedResult(int months, bool expected)
    {
        var product = new LoanProductBuilder()
            .WithTenureRange(3, 60)
            .Build();

        product.ValidateTenure(months).Should().Be(expected);
    }

    // ── IsDtiAcceptable ───────────────────────────────────────────────────────

    [Fact]
    public void IsDtiAcceptable_WhenDtiWithinThreshold_ReturnsTrue()
    {
        var product = new LoanProductBuilder().WithMaxDti(0.50m).Build();
        product.IsDtiAcceptable(0.45m).Should().BeTrue();
        product.IsDtiAcceptable(0.50m).Should().BeTrue();  // exactly at threshold
    }

    [Fact]
    public void IsDtiAcceptable_WhenDtiExceedsThreshold_ReturnsFalse()
    {
        var product = new LoanProductBuilder().WithMaxDti(0.50m).Build();
        product.IsDtiAcceptable(0.51m).Should().BeFalse();
    }

    [Fact]
    public void IsDtiAcceptable_WhenNoDtiRestriction_AlwaysReturnsTrue()
    {
        var product = new LoanProductBuilder().WithMaxDti(null).Build();
        product.IsDtiAcceptable(0.99m).Should().BeTrue();
        product.IsDtiAcceptable(1.50m).Should().BeTrue();
    }

    // ── IsEligible ────────────────────────────────────────────────────────────

    [Fact]
    public void IsEligible_WhenAllCriteriaMet_ReturnsEligible()
    {
        var product = new LoanProductBuilder()
            .WithMinCibil(650)
            .WithMinMonthlyIncome(25_000m)
            .WithAgeRange(18, 65)
            .Build();

        var borrower = new BorrowerBuilder()
            .WithKycStatus(KycStatus.Verified)
            .WithCibilScore(720)
            .WithMonthlyIncome(50_000m)
            .WithDateOfBirth(DateOnly.FromDateTime(DateTime.UtcNow).AddYears(-30))
            .Build();

        var (isEligible, reasons) = product.IsEligible(borrower);

        isEligible.Should().BeTrue();
        reasons.Should().BeEmpty();
    }

    [Fact]
    public void IsEligible_WhenKycNotVerified_ReturnsIneligible()
    {
        var product = new LoanProductBuilder().Build();
        var borrower = new BorrowerBuilder().WithKycStatus(KycStatus.Pending).Build();

        var (isEligible, reasons) = product.IsEligible(borrower);

        isEligible.Should().BeFalse();
        reasons.Should().ContainSingle(r => r.Contains("KYC"));
    }

    [Fact]
    public void IsEligible_WhenCibilScoreTooLow_ReturnsIneligible()
    {
        var product = new LoanProductBuilder().WithMinCibil(650).Build();
        var borrower = new BorrowerBuilder()
            .WithKycStatus(KycStatus.Verified)
            .WithCibilScore(600)
            .WithMonthlyIncome(50_000m)
            .WithDateOfBirth(DateOnly.FromDateTime(DateTime.UtcNow).AddYears(-30))
            .Build();

        var (isEligible, reasons) = product.IsEligible(borrower);

        isEligible.Should().BeFalse();
        reasons.Should().ContainSingle(r => r.Contains("CIBIL"));
    }

    [Fact]
    public void IsEligible_WhenCibilScoreNull_ReturnsIneligibleWithMessage()
    {
        var product = new LoanProductBuilder().WithMinCibil(650).Build();
        var borrower = new BorrowerBuilder()
            .WithKycStatus(KycStatus.Verified)
            .WithCibilScore(null)
            .WithMonthlyIncome(50_000m)
            .WithDateOfBirth(DateOnly.FromDateTime(DateTime.UtcNow).AddYears(-30))
            .Build();

        var (isEligible, reasons) = product.IsEligible(borrower);

        isEligible.Should().BeFalse();
        reasons.Should().ContainSingle(r => r.Contains("CIBIL score is not available"));
    }

    [Fact]
    public void IsEligible_WhenNoCibilRequirement_SkipsCibilCheck()
    {
        var product = new LoanProductBuilder().WithMinCibil(null).Build();
        var borrower = new BorrowerBuilder()
            .WithKycStatus(KycStatus.Verified)
            .WithCibilScore(null)          // no score, but product doesn't require it
            .WithMonthlyIncome(50_000m)
            .WithDateOfBirth(DateOnly.FromDateTime(DateTime.UtcNow).AddYears(-30))
            .Build();

        var (isEligible, _) = product.IsEligible(borrower);

        isEligible.Should().BeTrue();
    }

    [Fact]
    public void IsEligible_WhenIncomeTooLow_ReturnsIneligible()
    {
        var product = new LoanProductBuilder().WithMinMonthlyIncome(25_000m).Build();
        var borrower = new BorrowerBuilder()
            .WithKycStatus(KycStatus.Verified)
            .WithCibilScore(720)
            .WithMonthlyIncome(20_000m)
            .WithDateOfBirth(DateOnly.FromDateTime(DateTime.UtcNow).AddYears(-30))
            .Build();

        var (isEligible, reasons) = product.IsEligible(borrower);

        isEligible.Should().BeFalse();
        reasons.Should().ContainSingle(r => r.Contains("income"));
    }

    [Fact]
    public void IsEligible_WhenBorrowerTooYoung_ReturnsIneligible()
    {
        var product = new LoanProductBuilder().WithAgeRange(21, 65).Build();
        var borrower = new BorrowerBuilder()
            .WithKycStatus(KycStatus.Verified)
            .WithCibilScore(720)
            .WithMonthlyIncome(50_000m)
            .WithDateOfBirth(DateOnly.FromDateTime(DateTime.UtcNow).AddYears(-18)) // 18 years old
            .Build();

        var (isEligible, reasons) = product.IsEligible(borrower);

        isEligible.Should().BeFalse();
        reasons.Should().ContainSingle(r => r.Contains("21 years"));
    }

    [Fact]
    public void IsEligible_WhenMultipleCriteriaFail_ReturnsAllReasons()
    {
        var product = new LoanProductBuilder()
            .WithMinCibil(700)
            .WithMinMonthlyIncome(50_000m)
            .Build();

        var borrower = new BorrowerBuilder()
            .WithKycStatus(KycStatus.Pending)   // fails KYC
            .WithCibilScore(600)                // fails CIBIL
            .WithMonthlyIncome(20_000m)         // fails income
            .WithDateOfBirth(DateOnly.FromDateTime(DateTime.UtcNow).AddYears(-30))
            .Build();

        var (isEligible, reasons) = product.IsEligible(borrower);

        isEligible.Should().BeFalse();
        reasons.Should().HaveCount(3, "KYC, CIBIL, and income all fail");
    }

    // ── GetRequiredDocuments ──────────────────────────────────────────────────

    [Fact]
    public void GetRequiredDocuments_WhenValidJson_ReturnsDeserializedList()
    {
        var product = new LoanProductBuilder()
            .WithRequiredDocs("[0,1,2,3,4,5]")
            .Build();

        var docs = product.GetRequiredDocuments();
        docs.Should().HaveCount(6);
    }

    [Theory]
    [InlineData("[]")]
    [InlineData("")]
    [InlineData(null)]
    public void GetRequiredDocuments_WhenEmptyOrNull_ReturnsEmptyList(string? json)
    {
        var product = new LoanProductBuilder()
            .WithRequiredDocs(json ?? "[]")
            .Build();

        var docs = product.GetRequiredDocuments();
        docs.Should().BeEmpty();
    }
}
