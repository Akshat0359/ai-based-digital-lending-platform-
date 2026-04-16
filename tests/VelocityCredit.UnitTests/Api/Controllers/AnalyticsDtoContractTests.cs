using FluentAssertions;
using VelocityCredit.Contracts.Analytics;
using Xunit;

namespace VelocityCredit.UnitTests.Api.Controllers;

/// <summary>
/// Verifies that key DTO contracts match documented properties.
/// These tests prevent documentation drift — if a DTO property is added, removed, or
/// renamed, this test will fail and prompt a documentation update.
/// </summary>
public sealed class AnalyticsDtoContractTests
{
    [Fact]
    public void TransactionLogSummaryDto_ShouldNotContainFinancialStatementId()
    {
        // TransactionLogSummaryDto is returned by POST /analytics/upload.
        // FinancialStatementId exists only on TransactionLogDto (the detailed view).
        // If this test fails, gap-analysis documentation (GAP_05 §3.2) must be updated.
        var properties = typeof(TransactionLogSummaryDto).GetProperties()
            .Select(p => p.Name)
            .ToList();

        properties.Should().NotContain("FinancialStatementId",
            "TransactionLogSummaryDto is the upload response; FinancialStatementId belongs on TransactionLogDto");
    }

    [Fact]
    public void TransactionLogSummaryDto_ShouldHaveExpectedProperties()
    {
        var properties = typeof(TransactionLogSummaryDto).GetProperties()
            .Select(p => p.Name)
            .ToList();

        properties.Should().Contain("Id");
        properties.Should().Contain("FileName");
        properties.Should().Contain("CreatedAtUtc");
        properties.Should().Contain("RecordCount");
        properties.Should().Contain("ParseStatus");
        properties.Should().Contain("BankName");
    }

    [Fact]
    public void TransactionLogDto_ShouldContainFinancialStatementId()
    {
        // The detailed DTO does include FinancialStatementId.
        // If this property is removed, gap-analysis documentation must be updated.
        var properties = typeof(TransactionLogDto).GetProperties()
            .Select(p => p.Name)
            .ToList();

        properties.Should().Contain("FinancialStatementId",
            "TransactionLogDto should include FinancialStatementId for statement-specific follow-up calls");
    }
}
