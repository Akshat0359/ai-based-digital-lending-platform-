using FluentAssertions;
using VelocityCredit.Application.Analytics;
using Xunit;

namespace VelocityCredit.UnitTests.Application.Analytics;

[Trait("Category", "Unit")]
[Trait("Feature", "Analytics")]
public class TransactionCategoryTaxonomyTests
{
    [Fact]
    public void IncomeCategories_HasExactlyTenEntries()
    {
        TransactionCategoryTaxonomy.IncomeCategories.Should().HaveCount(10);
    }

    [Fact]
    public void ExpenseCategories_HasExactlyEighteenEntries()
    {
        TransactionCategoryTaxonomy.ExpenseCategories.Should().HaveCount(18);
    }

    [Fact]
    public void TransferCategories_HasExactlyTwoEntries()
    {
        TransactionCategoryTaxonomy.TransferCategories.Should().HaveCount(2);
    }

    [Fact]
    public void All_Contains30UniqueCategories()
    {
        TransactionCategoryTaxonomy.All.Should().HaveCount(30);
        TransactionCategoryTaxonomy.All.Distinct().Should().HaveCount(30,
            because: "all 30 category names must be unique");
    }

    [Fact]
    public void IncomeAndExpense_Buckets_AreDisjoint()
    {
        TransactionCategoryTaxonomy.IncomeCategories
            .Intersect(TransactionCategoryTaxonomy.ExpenseCategories)
            .Should().BeEmpty();
    }

    [Theory]
    [InlineData(TransactionCategoryTaxonomy.SalaryWages, true)]
    [InlineData(TransactionCategoryTaxonomy.EmiLoanRepayment, true)]
    [InlineData(TransactionCategoryTaxonomy.RentLease, true)]
    [InlineData(TransactionCategoryTaxonomy.SipMutualFundInvestment, true)]
    [InlineData(TransactionCategoryTaxonomy.SubscriptionMemberships, true)]
    [InlineData(TransactionCategoryTaxonomy.ShoppingRetail, false)]
    [InlineData(TransactionCategoryTaxonomy.TravelHolidays, false)]
    [InlineData(TransactionCategoryTaxonomy.Uncategorized, false)]
    public void IsInherentlyRecurring_MatchesDesignedSet(string category, bool expected)
    {
        TransactionCategoryTaxonomy.IsInherentlyRecurring(category).Should().Be(expected);
    }

    [Theory]
    [InlineData(TransactionCategoryTaxonomy.SalaryWages, true)]
    [InlineData(TransactionCategoryTaxonomy.OtherIncome, true)]
    [InlineData(TransactionCategoryTaxonomy.EmiLoanRepayment, false)]
    [InlineData(TransactionCategoryTaxonomy.Uncategorized, false)]
    public void IsIncomeCategory_MatchesBucket(string category, bool expected)
    {
        TransactionCategoryTaxonomy.IsIncomeCategory(category).Should().Be(expected);
    }

    [Theory]
    [InlineData(TransactionCategoryTaxonomy.EmiLoanRepayment, true)]
    [InlineData(TransactionCategoryTaxonomy.ShoppingRetail, true)]
    [InlineData(TransactionCategoryTaxonomy.SalaryWages, false)]
    [InlineData(TransactionCategoryTaxonomy.TransferInterAccount, false)]
    public void IsExpenseCategory_MatchesBucket(string category, bool expected)
    {
        TransactionCategoryTaxonomy.IsExpenseCategory(category).Should().Be(expected);
    }
}
