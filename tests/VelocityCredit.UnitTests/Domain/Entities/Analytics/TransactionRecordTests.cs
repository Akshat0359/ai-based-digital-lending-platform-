using VelocityCredit.Domain.Entities.Analytics;
using VelocityCredit.Domain.Enums;
using FluentAssertions;
using Xunit;

namespace VelocityCredit.UnitTests.Domain.Entities.Analytics;

[Trait("Category", "Unit")]
[Trait("Feature", "Analytics")]
[Trait("Entity", "TransactionRecord")]
public class TransactionRecordTests
{
    // ── OverrideCategory ──────────────────────────────────────────────────────

    [Fact]
    public void OverrideCategory_SetsUserCategoryOverride()
    {
        var record = CreateRecord(category: "Other");
        record.OverrideCategory("Groceries", "Swiggy");

        record.UserCategoryOverride.Should().Be("Groceries");
        record.SubCategory.Should().Be("Swiggy");
        record.Category.Should().Be("Other"); // Original preserved
    }

    [Fact]
    public void OverrideCategory_WithNullCategory_ThrowsArgumentException()
    {
        var record = CreateRecord();
        var act = () => record.OverrideCategory(null!);
        act.Should().Throw<ArgumentException>();
    }

    [Fact]
    public void OverrideCategory_WithWhitespaceCategory_ThrowsArgumentException()
    {
        var record = CreateRecord();
        var act = () => record.OverrideCategory("  ");
        act.Should().Throw<ArgumentException>();
    }

    [Fact]
    public void OverrideCategory_WithoutSubCategory_SetsSubCategoryToNull()
    {
        var record = CreateRecord(category: "Other");
        record.SubCategory = "PreviousSub";
        record.OverrideCategory("Shopping");

        record.UserCategoryOverride.Should().Be("Shopping");
        record.SubCategory.Should().BeNull();
    }

    // ── GetEffectiveCategory ──────────────────────────────────────────────────

    [Fact]
    public void GetEffectiveCategory_WhenNoOverride_ReturnsEngineCategory()
    {
        var record = CreateRecord(category: "Salary Income");
        record.GetEffectiveCategory().Should().Be("Salary Income");
    }

    [Fact]
    public void GetEffectiveCategory_WhenOverrideSet_ReturnsOverride()
    {
        var record = CreateRecord(category: "Other");
        record.UserCategoryOverride = "Groceries";
        record.GetEffectiveCategory().Should().Be("Groceries");
    }

    // ── Constructor Defaults ──────────────────────────────────────────────────

    [Fact]
    public void NewRecord_HasDefaultValues()
    {
        var record = new TransactionRecord();
        record.CategoryConfidence.Should().Be(1.0m);
        record.IsRecurring.Should().BeFalse();
    }

    // ── Helpers ───────────────────────────────────────────────────────────────

    private static TransactionRecord CreateRecord(
        string category = "Salary Income",
        TransactionType type = TransactionType.Credit)
    {
        return new TransactionRecord
        {
            TransactionLogId = Guid.NewGuid(),
            RowNumber = 1,
            TransactionDate = DateOnly.FromDateTime(DateTime.UtcNow),
            Description = "SALARY CREDIT FROM ABC CORP",
            Amount = 50_000m,
            TransactionType = type,
            Category = category,
        };
    }
}
