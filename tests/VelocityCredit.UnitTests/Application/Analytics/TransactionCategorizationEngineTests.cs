using FluentAssertions;
using VelocityCredit.Application.Analytics;
using Xunit;

namespace VelocityCredit.UnitTests.Application.Analytics;

[Trait("Category", "Unit")]
[Trait("Feature", "Analytics")]
public class TransactionCategorizationEngineTests
{
    private readonly TransactionCategorizationEngine _sut = new();

    // ── Income categories ─────────────────────────────────────────────────────

    [Theory]
    [InlineData("NEFT SALARY FROM ACME CORP", "Salary Income", true)]
    [InlineData("PAYROLL CREDIT MAY 2024", "Salary Income", true)]
    [InlineData("CTC DEPOSIT", "Salary Income", true)]
    [InlineData("Freelance payment from client", "Freelance", true)]
    [InlineData("INTEREST CREDIT ON FD", "Interest Income", true)]
    [InlineData("INT.CR. SAVINGS ACCOUNT", "Interest Income", true)]
    [InlineData("REFUND FROM AMAZON", "Refund", true)]
    [InlineData("CASHBACK REWARD", "Refund", true)]
    public void Categorise_IncomeKeywords_ReturnsCorrectCategoryAndIsIncome(
        string description, string expectedCategory, bool expectedIsIncome)
    {
        var result = _sut.Categorise(description);

        result.Category.Should().Be(expectedCategory);
        result.IsIncome.Should().Be(expectedIsIncome);
        result.Confidence.Should().Be(1.0m);
    }

    // ── Expense categories ────────────────────────────────────────────────────

    [Theory]
    [InlineData("EMI DEBIT HOME LOAN", "EMI / Loan")]
    [InlineData("RENT PAYMENT TO LANDLORD", "Rent")]
    [InlineData("SWIGGY ORDER #12345", "Groceries")]
    [InlineData("ZOMATO FOOD DELIVERY", "Groceries")]
    [InlineData("ELECTRICITY BILL TATA POWER", "Utilities")]
    [InlineData("JIO MOBILE RECHARGE", "Utilities")]
    [InlineData("LIC INSURANCE POLICY", "Insurance")]
    [InlineData("PETROL PUMP HP", "Fuel")]
    [InlineData("COLLEGE TUITION FEE", "Education")]
    [InlineData("APOLLO HOSPITAL BILLING", "Medical")]
    [InlineData("AMAZON PAY SHOPPING", "Shopping")]
    [InlineData("NETFLIX SUBSCRIPTION", "Entertainment")]
    [InlineData("ATM WITHDRAWAL SBI", "ATM / Cash")]
    [InlineData("UPI/GOOGLE PAY/FRIEND", "Transfer")]
    [InlineData("NEFT TO JOHN DOE", "Transfer")]
    public void Categorise_ExpenseKeywords_ReturnsCorrectCategory(
        string description, string expectedCategory)
    {
        var result = _sut.Categorise(description);

        result.Category.Should().Be(expectedCategory);
        result.IsIncome.Should().BeFalse();
        result.Confidence.Should().Be(1.0m);
    }

    // ── Unknown category ──────────────────────────────────────────────────────

    [Theory]
    [InlineData("MISC CHARGE XYZ")]
    [InlineData("FEE DEBIT")]
    [InlineData("")]
    public void Categorise_NoMatchingKeyword_ReturnsOther(string description)
    {
        var result = _sut.Categorise(description);

        result.Category.Should().Be("Other");
        result.Confidence.Should().Be(0.5m);
    }

    // ── SubCategory ───────────────────────────────────────────────────────────

    [Fact]
    public void Categorise_LongKeyword_ReturnsSubCategory()
    {
        var result = _sut.Categorise("SALARY CREDIT FROM COMPANY");

        result.SubCategory.Should().NotBeNull();
        result.SubCategory.Should().Be("Salary");
    }

    [Fact]
    public void Categorise_ShortKeyword_ReturnsNullSubCategory()
    {
        var result = _sut.Categorise("UPI TRANSFER");

        // "upi" is 3 chars, should return null subcategory
        result.SubCategory.Should().BeNull();
    }

    // ── Case insensitivity ────────────────────────────────────────────────────

    [Fact]
    public void Categorise_CaseInsensitive()
    {
        var upper = _sut.Categorise("SALARY DEPOSIT");
        var lower = _sut.Categorise("salary deposit");
        var mixed = _sut.Categorise("Salary Deposit");

        upper.Category.Should().Be(lower.Category);
        lower.Category.Should().Be(mixed.Category);
    }
}
