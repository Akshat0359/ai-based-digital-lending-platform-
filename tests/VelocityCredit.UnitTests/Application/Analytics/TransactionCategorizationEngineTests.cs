using FluentAssertions;
using VelocityCredit.Application.Analytics;
using Xunit;

namespace VelocityCredit.UnitTests.Application.Analytics;

[Trait("Category", "Unit")]
[Trait("Feature", "Analytics")]
public class TransactionCategorizationEngineTests
{
    private readonly TransactionCategorizationEngine _sut = new();

    // ── Income categories (isCredit = true) ──────────────────────────────────

    [Theory]
    [InlineData("NEFT SALARY FROM ACME CORP", TransactionCategoryTaxonomy.SalaryWages)]
    [InlineData("PAYROLL CREDIT MAY 2024", TransactionCategoryTaxonomy.SalaryWages)]
    [InlineData("CTC DEPOSIT", TransactionCategoryTaxonomy.SalaryWages)]
    [InlineData("Freelance payment from client", TransactionCategoryTaxonomy.FreelanceConsulting)]
    [InlineData("INTEREST CREDIT ON FD", TransactionCategoryTaxonomy.InterestIncome)]
    [InlineData("INT.CR. SAVINGS ACCOUNT", TransactionCategoryTaxonomy.InterestIncome)]
    [InlineData("REFUND FROM AMAZON", TransactionCategoryTaxonomy.RefundReversal)]
    [InlineData("CASHBACK REWARD", TransactionCategoryTaxonomy.RefundReversal)]
    [InlineData("DIVIDEND HDFC MUTUAL FUND", TransactionCategoryTaxonomy.DividendInvestmentReturns)]
    [InlineData("RENT RECEIVED FROM TENANT", TransactionCategoryTaxonomy.RentalIncome)]
    [InlineData("PENSION CREDIT", TransactionCategoryTaxonomy.GovernmentBenefits)]
    public void Categorise_Credit_KnownIncomeKeywords_ReturnsCorrectCategory(
        string description, string expectedCategory)
    {
        var result = _sut.Categorise(description, isCredit: true);

        result.Category.Should().Be(expectedCategory);
        result.IsIncome.Should().BeTrue();
        result.Confidence.Should().Be(1.0m);
    }

    // ── Expense categories (isCredit = false) ────────────────────────────────

    [Theory]
    [InlineData("EMI DEBIT HOME LOAN", TransactionCategoryTaxonomy.EmiLoanRepayment)]
    [InlineData("RENT PAYMENT TO LANDLORD", TransactionCategoryTaxonomy.RentLease)]
    [InlineData("SWIGGY ORDER #12345", TransactionCategoryTaxonomy.DiningFoodDelivery)]
    [InlineData("ZOMATO FOOD DELIVERY", TransactionCategoryTaxonomy.DiningFoodDelivery)]
    [InlineData("BIGBASKET GROCERIES", TransactionCategoryTaxonomy.GroceriesEssentials)]
    [InlineData("ELECTRICITY BILL TATA POWER", TransactionCategoryTaxonomy.UtilitiesBills)]
    [InlineData("JIO MOBILE RECHARGE", TransactionCategoryTaxonomy.UtilitiesBills)]
    [InlineData("LIC INSURANCE POLICY", TransactionCategoryTaxonomy.InsurancePremium)]
    [InlineData("PETROL PUMP HP ", TransactionCategoryTaxonomy.FuelTransportation)]
    [InlineData("COLLEGE TUITION FEE", TransactionCategoryTaxonomy.EducationLearning)]
    [InlineData("APOLLO HOSPITAL BILLING", TransactionCategoryTaxonomy.MedicalHealthcare)]
    [InlineData("AMAZON PAY SHOPPING", TransactionCategoryTaxonomy.ShoppingRetail)]
    [InlineData("NETFLIX SUBSCRIPTION", TransactionCategoryTaxonomy.SubscriptionMemberships)]
    [InlineData("ATM WITHDRAWAL SBI", TransactionCategoryTaxonomy.AtmCashWithdrawal)]
    [InlineData("SIP HDFC MUTUAL FUND", TransactionCategoryTaxonomy.SipMutualFundInvestment)]
    [InlineData("CREDIT CARD PAYMENT HDFC", TransactionCategoryTaxonomy.CreditCardPayment)]
    [InlineData("MAKEMYTRIP FLIGHT BOOKING", TransactionCategoryTaxonomy.TravelHolidays)]
    [InlineData("SALON HAIRCUT", TransactionCategoryTaxonomy.PersonalCareLifestyle)]
    [InlineData("DONATION TO NGO", TransactionCategoryTaxonomy.CharityDonations)]
    [InlineData("INCOME TAX CHALLAN", TransactionCategoryTaxonomy.GovernmentTax)]
    [InlineData("NEFT TO JOHN DOE", TransactionCategoryTaxonomy.TransferInterAccount)]
    [InlineData("UPI/GOOGLE PAY/FRIEND", TransactionCategoryTaxonomy.TransferInterAccount)]
    public void Categorise_Debit_KnownExpenseKeywords_ReturnsCorrectCategory(
        string description, string expectedCategory)
    {
        var result = _sut.Categorise(description, isCredit: false);

        result.Category.Should().Be(expectedCategory);
        result.Confidence.Should().Be(1.0m);
    }

    // ── Unknown description ──────────────────────────────────────────────────

    [Theory]
    [InlineData("MISC CHARGE XYZ")]
    [InlineData("FEE DEBIT")]
    [InlineData("")]
    [InlineData("   ")]
    public void Categorise_Debit_NoMatchingKeyword_ReturnsUncategorized(string description)
    {
        var result = _sut.Categorise(description, isCredit: false);

        result.Category.Should().Be(TransactionCategoryTaxonomy.Uncategorized);
        result.IsIncome.Should().BeFalse();
    }

    [Fact]
    public void Categorise_Credit_NoMatchingKeyword_ReturnsOtherIncome()
    {
        var result = _sut.Categorise("SOME UNEXPECTED CREDIT", isCredit: true);

        result.Category.Should().Be(TransactionCategoryTaxonomy.OtherIncome);
        result.IsIncome.Should().BeTrue();
    }

    // ── Credit/Debit disambiguation (same keyword, different direction) ──────

    [Fact]
    public void Categorise_Interest_IsCredit_ReturnsInterestIncome()
    {
        var result = _sut.Categorise("INTEREST CREDIT", isCredit: true);

        result.Category.Should().Be(TransactionCategoryTaxonomy.InterestIncome);
        result.IsIncome.Should().BeTrue();
    }

    [Fact]
    public void Categorise_Insurance_IsDebit_ReturnsInsurancePremium()
    {
        var result = _sut.Categorise("LIC INSURANCE PREMIUM", isCredit: false);

        result.Category.Should().Be(TransactionCategoryTaxonomy.InsurancePremium);
        result.IsIncome.Should().BeFalse();
    }

    [Fact]
    public void Categorise_SalaryDescription_DebitDirection_DoesNotMatchSalary()
    {
        // A "salary" keyword on a debit row must not be categorized as income.
        // The keyword-only engine should skip income-direction rules for debits
        // and fall through to another rule or the uncategorized fallback.
        var result = _sut.Categorise("SALARY REVERSAL DEBIT", isCredit: false);

        result.Category.Should().NotBe(TransactionCategoryTaxonomy.SalaryWages);
        result.IsIncome.Should().BeFalse();
    }

    // ── IsLikelyRecurring flag ───────────────────────────────────────────────

    [Theory]
    [InlineData("EMI HOME LOAN", false, true)]       // EMI → recurring
    [InlineData("RENT LANDLORD", false, true)]       // Rent → recurring
    [InlineData("NETFLIX", false, true)]             // Subscription → recurring
    [InlineData("SIP MUTUAL FUND", false, true)]     // SIP → recurring
    [InlineData("SALARY CREDIT", true, true)]        // Salary → recurring
    [InlineData("AMAZON SHOPPING", false, false)]    // Shopping → not recurring
    [InlineData("FLIGHT BOOKING", false, false)]     // Travel → not recurring
    public void Categorise_IsLikelyRecurring_MatchesTaxonomy(
        string description, bool isCredit, bool expectedRecurring)
    {
        var result = _sut.Categorise(description, isCredit);

        result.IsLikelyRecurring.Should().Be(expectedRecurring);
    }

    // ── Case insensitivity ───────────────────────────────────────────────────

    [Fact]
    public void Categorise_CaseInsensitive()
    {
        var upper = _sut.Categorise("SALARY DEPOSIT", isCredit: true);
        var lower = _sut.Categorise("salary deposit", isCredit: true);
        var mixed = _sut.Categorise("Salary Deposit", isCredit: true);

        upper.Category.Should().Be(lower.Category);
        lower.Category.Should().Be(mixed.Category);
    }

    // ── Backward-compatible overload (no isCredit provided) ──────────────────

    [Fact]
    public void Categorise_NoDirection_DefaultsToExpensePath()
    {
        // Calling without isCredit keeps backward compatibility: income-only
        // rules are skipped and the result is treated as a debit.
        var result = _sut.Categorise("SWIGGY ORDER");

        result.Category.Should().Be(TransactionCategoryTaxonomy.DiningFoodDelivery);
        result.IsIncome.Should().BeFalse();
    }
}
