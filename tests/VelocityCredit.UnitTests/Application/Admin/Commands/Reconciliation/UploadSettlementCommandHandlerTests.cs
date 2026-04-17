using System.Text;
using FluentAssertions;
using Microsoft.Extensions.Logging.Abstractions;
using VelocityCredit.Application.Admin.Commands.Reconciliation;
using Xunit;

namespace VelocityCredit.UnitTests.Application.Admin.Commands.Reconciliation;

[Trait("Category", "Unit")]
[Trait("Feature", "Reconciliation")]
public class UploadSettlementCommandHandlerTests
{
    private readonly UploadSettlementCommandHandler _sut =
        new(NullLogger<UploadSettlementCommandHandler>.Instance);

    private static readonly DateOnly ValidDate =
        DateOnly.FromDateTime(DateTime.UtcNow.AddDays(-1));

    private static byte[] Csv(string content) =>
        Encoding.UTF8.GetBytes(content);

    private static UploadSettlementCommand Cmd(byte[] bytes, DateOnly? date = null) =>
        new(bytes, "settlement.csv", date ?? ValidDate);

    [Fact]
    public async Task Handle_EmptyFile_ReturnsFailure()
    {
        var result = await _sut.Handle(Cmd([]), CancellationToken.None);

        result.IsSuccess.Should().BeFalse();
        result.Error.Should().Contain("empty");
    }

    [Fact]
    public async Task Handle_FutureSettlementDate_ReturnsFailure()
    {
        var content = "payment_id,settlement_id,amount\npay_1,setl_1,100.00\n";
        var future = DateOnly.FromDateTime(DateTime.UtcNow.AddDays(2));

        var result = await _sut.Handle(Cmd(Csv(content), future), CancellationToken.None);

        result.IsSuccess.Should().BeFalse();
        result.Error.Should().Contain("future");
    }

    [Fact]
    public async Task Handle_MissingHeaderRow_ReturnsFailure()
    {
        var result = await _sut.Handle(Cmd(Csv(string.Empty + "\n")), CancellationToken.None);

        result.IsSuccess.Should().BeFalse();
        result.Error.Should().Contain("no header");
    }

    [Fact]
    public async Task Handle_MissingRequiredColumn_ReturnsFailure()
    {
        var content = "payment_id,amount\npay_1,100.00\n";

        var result = await _sut.Handle(Cmd(Csv(content)), CancellationToken.None);

        result.IsSuccess.Should().BeFalse();
        result.Error.Should().Contain("settlement_id");
    }

    [Fact]
    public async Task Handle_AllValidRows_ReturnsSuccessWithCounts()
    {
        var content =
            "payment_id,settlement_id,amount\n" +
            "pay_1,setl_1,100.00\n" +
            "pay_2,setl_1,250.50\n" +
            "pay_3,setl_2,75.00\n";

        var result = await _sut.Handle(Cmd(Csv(content)), CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        result.Value!.TotalRows.Should().Be(3);
        result.Value.ValidRows.Should().Be(3);
        result.Value.SkippedRows.Should().Be(0);
        result.Value.Warnings.Should().BeEmpty();
        result.Value.UploadId.Should().NotBe(Guid.Empty);
    }

    [Fact]
    public async Task Handle_MixedInvalidRows_RecordsWarningsAndCountsSkipped()
    {
        var content =
            "payment_id,settlement_id,amount\n" +
            "pay_1,setl_1,100.00\n" +
            ",setl_2,50.00\n" +                 // empty payment_id
            "pay_3,,75.00\n" +                  // empty settlement_id
            "pay_4,setl_4,-10.00\n" +           // negative amount
            "pay_5,setl_5,notanumber\n" +       // invalid amount
            "\n" +                              // blank line — skipped silently
            "pay_6,setl_6\n";                   // too few columns

        var result = await _sut.Handle(Cmd(Csv(content)), CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        result.Value!.TotalRows.Should().Be(6); // blank line is not counted
        result.Value.ValidRows.Should().Be(1);
        result.Value.SkippedRows.Should().Be(5);
        result.Value.Warnings.Should().HaveCountGreaterThan(0);
        result.Value.Warnings.Should().Contain(w => w.Contains("payment_id"));
        result.Value.Warnings.Should().Contain(w => w.Contains("settlement_id"));
        result.Value.Warnings.Should().Contain(w => w.Contains("invalid amount"));
    }

    [Fact]
    public async Task Handle_QuotedFieldsWithEscapedQuotes_ParsesCorrectly()
    {
        var content =
            "payment_id,settlement_id,amount,notes\n" +
            "\"pay_1\",\"setl_1\",\"100.00\",\"A \"\"quoted\"\" note\"\n";

        var result = await _sut.Handle(Cmd(Csv(content)), CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        result.Value!.ValidRows.Should().Be(1);
        result.Value.SkippedRows.Should().Be(0);
    }

    [Fact]
    public async Task Handle_ManyInvalidRows_TruncatesWarningList()
    {
        var sb = new StringBuilder("payment_id,settlement_id,amount\n");
        for (int i = 0; i < 80; i++)
        {
            sb.AppendLine(",,bad"); // each row triggers a warning
        }

        var result = await _sut.Handle(Cmd(Csv(sb.ToString())), CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        result.Value!.Warnings.Length.Should().BeLessOrEqualTo(51); // 50 + truncation notice
        result.Value.Warnings.Should().Contain(w => w.Contains("truncated"));
    }

    [Fact]
    public async Task Handle_HeaderCaseInsensitive_Succeeds()
    {
        var content =
            "PAYMENT_ID,Settlement_Id,AMOUNT\n" +
            "pay_1,setl_1,100.00\n";

        var result = await _sut.Handle(Cmd(Csv(content)), CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        result.Value!.ValidRows.Should().Be(1);
    }
}
