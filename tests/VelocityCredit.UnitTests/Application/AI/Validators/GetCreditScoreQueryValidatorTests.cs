using FluentAssertions;
using FluentValidation.TestHelper;
using VelocityCredit.Application.AI.Queries.GetCreditScore;
using VelocityCredit.Application.AI.Validators;
using Xunit;

namespace VelocityCredit.UnitTests.Application.AI.Validators;

[Trait("Category", "Unit")]
[Trait("Feature", "AI")]
[Trait("Validator", "GetCreditScoreQuery")]
public class GetCreditScoreQueryValidatorTests
{
    private readonly GetCreditScoreQueryValidator _validator = new();

    [Fact]
    public void Valid_Query_PassesValidation()
    {
        var query = new GetCreditScoreQuery(
            Guid.NewGuid(), Guid.NewGuid(), null, 500_000m, 36, 15_000m);

        var result = _validator.TestValidate(query);
        result.ShouldNotHaveAnyValidationErrors();
    }

    [Fact]
    public void Empty_BorrowerId_Fails()
    {
        var query = new GetCreditScoreQuery(
            Guid.Empty, Guid.NewGuid(), null, 500_000m, 36, 15_000m);

        var result = _validator.TestValidate(query);
        result.ShouldHaveValidationErrorFor(x => x.BorrowerId);
    }

    [Fact]
    public void Empty_LoanProductId_Fails()
    {
        var query = new GetCreditScoreQuery(
            Guid.NewGuid(), Guid.Empty, null, 500_000m, 36, 15_000m);

        var result = _validator.TestValidate(query);
        result.ShouldHaveValidationErrorFor(x => x.LoanProductId);
    }

    [Fact]
    public void Empty_LoanApplicationId_WhenProvided_Fails()
    {
        var query = new GetCreditScoreQuery(
            Guid.NewGuid(), Guid.NewGuid(), Guid.Empty, 500_000m, 36, 15_000m);

        var result = _validator.TestValidate(query);
        result.ShouldHaveValidationErrorFor(x => x.LoanApplicationId);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1000)]
    public void ZeroOrNegative_LoanAmount_Fails(decimal amount)
    {
        var query = new GetCreditScoreQuery(
            Guid.NewGuid(), Guid.NewGuid(), null, amount, 36, 15_000m);

        var result = _validator.TestValidate(query);
        result.ShouldHaveValidationErrorFor(x => x.LoanAmount);
    }

    [Fact]
    public void LoanAmount_ExceedsMax_Fails()
    {
        var query = new GetCreditScoreQuery(
            Guid.NewGuid(), Guid.NewGuid(), null, 60_00_000m, 36, 15_000m);

        var result = _validator.TestValidate(query);
        result.ShouldHaveValidationErrorFor(x => x.LoanAmount);
    }

    [Theory]
    [InlineData(2)]
    [InlineData(85)]
    public void TenureMonths_OutOfRange_Fails(int months)
    {
        var query = new GetCreditScoreQuery(
            Guid.NewGuid(), Guid.NewGuid(), null, 500_000m, months, 15_000m);

        var result = _validator.TestValidate(query);
        result.ShouldHaveValidationErrorFor(x => x.TenureMonths);
    }

    [Theory]
    [InlineData(3)]
    [InlineData(84)]
    public void TenureMonths_AtBoundary_Passes(int months)
    {
        var query = new GetCreditScoreQuery(
            Guid.NewGuid(), Guid.NewGuid(), null, 500_000m, months, 15_000m);

        var result = _validator.TestValidate(query);
        result.ShouldNotHaveValidationErrorFor(x => x.TenureMonths);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-500)]
    public void ZeroOrNegative_ProposedEmi_Fails(decimal emi)
    {
        var query = new GetCreditScoreQuery(
            Guid.NewGuid(), Guid.NewGuid(), null, 500_000m, 36, emi);

        var result = _validator.TestValidate(query);
        result.ShouldHaveValidationErrorFor(x => x.ProposedEmi);
    }
}
