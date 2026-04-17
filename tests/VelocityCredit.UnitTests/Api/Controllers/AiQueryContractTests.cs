using FluentAssertions;
using VelocityCredit.Application.AI.Queries.GetCreditScore;
using Xunit;

namespace VelocityCredit.UnitTests.Api.Controllers;

/// <summary>
/// Verifies that AI query contracts match documented fields.
/// These tests prevent documentation drift for the GetCreditScore contract.
/// The query now includes an optional LoanApplicationId to bridge AI scoring
/// with the lending review pipeline.
/// </summary>
public sealed class AiQueryContractTests
{
    [Fact]
    public void GetCreditScoreQuery_ShouldContainLoanApplicationId()
    {
        // The optional LoanApplicationId parameter closes the GAP_05 §3.3
        // contract linkage between AI scoring output and LoanApplication.
        var paramNames = typeof(GetCreditScoreQuery)
            .GetConstructors()
            .SelectMany(c => c.GetParameters())
            .Select(p => p.Name)
            .ToList();

        paramNames.Should().Contain("LoanApplicationId",
            "the score query now supports optional linkage to a loan application");
    }

    [Fact]
    public void GetCreditScoreQuery_ShouldHaveExpectedParameters()
    {
        var paramNames = typeof(GetCreditScoreQuery)
            .GetConstructors()
            .SelectMany(c => c.GetParameters())
            .Select(p => p.Name)
            .ToList();

        paramNames.Should().Contain("BorrowerId");
        paramNames.Should().Contain("LoanProductId");
        paramNames.Should().Contain("LoanApplicationId");
        paramNames.Should().Contain("LoanAmount");
        paramNames.Should().Contain("TenureMonths");
        paramNames.Should().Contain("ProposedEmi");
    }
}
