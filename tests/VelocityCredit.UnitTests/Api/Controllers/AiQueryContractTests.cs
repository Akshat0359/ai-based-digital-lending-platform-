using FluentAssertions;
using VelocityCredit.Application.AI.Queries.GetCreditScore;
using Xunit;

namespace VelocityCredit.UnitTests.Api.Controllers;

/// <summary>
/// Verifies that AI query contracts match documented fields.
/// These tests prevent documentation drift — e.g., if LoanApplicationId is added
/// to GetCreditScoreQuery in the future, the gap-analysis docs must be updated to
/// reflect that the contract gap has been closed.
/// </summary>
public sealed class AiQueryContractTests
{
    [Fact]
    public void GetCreditScoreQuery_ShouldNotContainLoanApplicationId()
    {
        // As documented in GAP_05 §3.3, GetCreditScoreQuery does NOT include LoanApplicationId.
        // This is a known contract gap. When this property IS added, this test should be updated
        // to verify its presence, and GAP_05 §3.3 should be updated to mark the gap as resolved.
        var paramNames = typeof(GetCreditScoreQuery)
            .GetConstructors()
            .SelectMany(c => c.GetParameters())
            .Select(p => p.Name)
            .ToList();

        paramNames.Should().NotContain("LoanApplicationId",
            "GetCreditScoreQuery does not yet include LoanApplicationId — " +
            "update GAP_05 §3.3 when this changes");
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
        paramNames.Should().Contain("LoanAmount");
        paramNames.Should().Contain("TenureMonths");
        paramNames.Should().Contain("ProposedEmi");
    }
}
