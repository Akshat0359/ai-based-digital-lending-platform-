using System.Text;
using FluentAssertions;
using VelocityCredit.Infrastructure.Parsers;
using Xunit;

namespace VelocityCredit.UnitTests.Infrastructure.Parsers;

[Trait("Category", "Unit")]
[Trait("Feature", "Parsers")]
public class CsvTransactionParserTests
{
    private readonly CsvTransactionParser _sut = new();

    // ── Row numbers are preserved from the source file ───────────────────────

    [Fact]
    public async Task ParseAsync_RowNumbersPreserved_FromSourceFile()
    {
        var csv = """
                  Date,Description,Debit,Credit,Balance
                  01/01/2024,Salary Credit,,50000.00,50000.00
                  02/01/2024,Rent Payment,15000.00,,35000.00
                  03/01/2024,Grocery,500.00,,34500.00
                  """;

        var result = await ParseCsvAsync(csv);

        result.Errors.Should().BeEmpty();
        result.Rows.Should().HaveCount(3);

        // Header is row 1, data rows start at 2
        result.Rows[0].RowNumber.Should().Be(2);
        result.Rows[1].RowNumber.Should().Be(3);
        result.Rows[2].RowNumber.Should().Be(4);
    }

    // ── Credit-only layout is accepted ───────────────────────────────────────

    [Fact]
    public async Task ParseAsync_CreditOnlyLayout_AcceptsFile()
    {
        var csv = """
                  Date,Description,Credit,Balance
                  01/01/2024,Salary Credit,50000.00,50000.00
                  """;

        var result = await ParseCsvAsync(csv);

        result.Errors.Should().BeEmpty();
        result.Rows.Should().HaveCount(1);
        result.Rows[0].Amount.Should().Be(50000.00m);
    }

    // ── Missing Date column fails gracefully ─────────────────────────────────

    [Fact]
    public async Task ParseAsync_MissingRequiredColumns_ReturnsError()
    {
        var csv = """
                  Description,Notes
                  Some transaction,A note
                  """;

        var result = await ParseCsvAsync(csv);

        result.Errors.Should().ContainSingle()
            .Which.Message.Should().Contain("Could not detect required columns");
    }

    // ── Empty file returns no rows ───────────────────────────────────────────

    [Fact]
    public async Task ParseAsync_EmptyFile_ReturnsEmptyResult()
    {
        var result = await ParseCsvAsync(string.Empty);

        result.Rows.Should().BeEmpty();
        result.Errors.Should().BeEmpty();
    }

    // ── Bank detection from header ───────────────────────────────────────────

    [Fact]
    public async Task ParseAsync_HdfcHeader_DetectsBank()
    {
        var csv = """
                  HDFC Bank Statement - Date,Narration,Debit,Credit,Balance
                  01/01/2024,Salary,0,50000.00,50000.00
                  """;

        var result = await ParseCsvAsync(csv);

        result.DetectedBankName.Should().Be("HDFC Bank");
    }

    // ── Skips blank lines ────────────────────────────────────────────────────

    [Fact]
    public async Task ParseAsync_BlankLinesSkipped_RowNumbersStillCorrect()
    {
        var csv = "Date,Description,Amount,Balance\n01/01/2024,Salary,50000.00,50000.00\n\n03/01/2024,Rent,-15000.00,35000.00\n";

        var result = await ParseCsvAsync(csv);

        result.Rows.Should().HaveCount(2);
        // Row 2 (first data), blank line was row 3, second data is row 4
        result.Rows[0].RowNumber.Should().Be(2);
        result.Rows[1].RowNumber.Should().Be(4);
    }

    // ── Helpers ──────────────────────────────────────────────────────────────

    private async Task<VelocityCredit.Application.Abstractions.ParseResult> ParseCsvAsync(string csvContent)
    {
        using var stream = new MemoryStream(Encoding.UTF8.GetBytes(csvContent));
        return await _sut.ParseAsync(stream);
    }
}
