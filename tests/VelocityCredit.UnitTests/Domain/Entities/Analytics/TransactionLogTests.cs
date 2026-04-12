using VelocityCredit.Domain.Entities.Analytics;
using VelocityCredit.Domain.Enums;
using FluentAssertions;
using Xunit;

namespace VelocityCredit.UnitTests.Domain.Entities.Analytics;

[Trait("Category", "Unit")]
[Trait("Feature", "Analytics")]
[Trait("Entity", "TransactionLog")]
public class TransactionLogTests
{
    // ── StartParsing ──────────────────────────────────────────────────────────

    [Fact]
    public void StartParsing_WhenPending_TransitionsToParsing()
    {
        var log = CreateLog(ParseStatus.Pending);
        log.StartParsing();
        log.ParseStatus.Should().Be(ParseStatus.Parsing);
    }

    [Theory]
    [InlineData(ParseStatus.Parsing)]
    [InlineData(ParseStatus.Parsed)]
    [InlineData(ParseStatus.PartiallyParsed)]
    [InlineData(ParseStatus.Failed)]
    public void StartParsing_WhenNotPending_ThrowsInvalidOperation(ParseStatus status)
    {
        var log = CreateLog(status);
        var act = () => log.StartParsing();
        act.Should().Throw<InvalidOperationException>();
    }

    // ── CompleteParsing ───────────────────────────────────────────────────────

    [Fact]
    public void CompleteParsing_WhenParsing_TransitionsToParsed()
    {
        var log = CreateLog(ParseStatus.Parsing);
        var parsedAt = DateTime.UtcNow;

        log.CompleteParsing(150, parsedAt, 2500);

        log.ParseStatus.Should().Be(ParseStatus.Parsed);
        log.RecordCount.Should().Be(150);
        log.ParsedAt.Should().Be(parsedAt);
        log.ParseDurationMs.Should().Be(2500);
    }

    [Fact]
    public void CompleteParsing_WithZeroRecords_Allowed()
    {
        var log = CreateLog(ParseStatus.Parsing);
        log.CompleteParsing(0, DateTime.UtcNow, 100);
        log.ParseStatus.Should().Be(ParseStatus.Parsed);
        log.RecordCount.Should().Be(0);
    }

    [Theory]
    [InlineData(ParseStatus.Pending)]
    [InlineData(ParseStatus.Parsed)]
    [InlineData(ParseStatus.Failed)]
    public void CompleteParsing_WhenNotParsing_ThrowsInvalidOperation(ParseStatus status)
    {
        var log = CreateLog(status);
        var act = () => log.CompleteParsing(10, DateTime.UtcNow, 100);
        act.Should().Throw<InvalidOperationException>();
    }

    // ── CompleteWithErrors ────────────────────────────────────────────────────

    [Fact]
    public void CompleteWithErrors_WhenParsing_TransitionsToPartiallyParsed()
    {
        var log = CreateLog(ParseStatus.Parsing);
        var parsedAt = DateTime.UtcNow;

        log.CompleteWithErrors(80, "[{\"row\":5,\"error\":\"Invalid date\"}]", parsedAt, 3000);

        log.ParseStatus.Should().Be(ParseStatus.PartiallyParsed);
        log.RecordCount.Should().Be(80);
        log.ParseErrors.Should().Contain("Invalid date");
        log.ParsedAt.Should().Be(parsedAt);
        log.ParseDurationMs.Should().Be(3000);
    }

    [Fact]
    public void CompleteWithErrors_WhenNotParsing_ThrowsInvalidOperation()
    {
        var log = CreateLog(ParseStatus.Pending);
        var act = () => log.CompleteWithErrors(10, "[]", DateTime.UtcNow, 100);
        act.Should().Throw<InvalidOperationException>();
    }

    // ── FailParsing ───────────────────────────────────────────────────────────

    [Fact]
    public void FailParsing_WhenParsing_TransitionsToFailed()
    {
        var log = CreateLog(ParseStatus.Parsing);
        var parsedAt = DateTime.UtcNow;

        log.FailParsing("Unsupported file format", parsedAt);

        log.ParseStatus.Should().Be(ParseStatus.Failed);
        log.ParseErrors.Should().Be("Unsupported file format");
        log.ParsedAt.Should().Be(parsedAt);
    }

    [Theory]
    [InlineData(ParseStatus.Pending)]
    [InlineData(ParseStatus.Parsed)]
    [InlineData(ParseStatus.Failed)]
    public void FailParsing_WhenNotParsing_ThrowsInvalidOperation(ParseStatus status)
    {
        var log = CreateLog(status);
        var act = () => log.FailParsing("error", DateTime.UtcNow);
        act.Should().Throw<InvalidOperationException>();
    }

    // ── Input Validation ──────────────────────────────────────────────────────

    [Fact]
    public void CompleteParsing_WithNegativeRecordCount_ThrowsArgumentOutOfRange()
    {
        var log = CreateLog(ParseStatus.Parsing);
        var act = () => log.CompleteParsing(-1, DateTime.UtcNow, 100);
        act.Should().Throw<ArgumentOutOfRangeException>();
    }

    [Fact]
    public void CompleteParsing_WithNegativeDurationMs_ThrowsArgumentOutOfRange()
    {
        var log = CreateLog(ParseStatus.Parsing);
        var act = () => log.CompleteParsing(10, DateTime.UtcNow, -500);
        act.Should().Throw<ArgumentOutOfRangeException>();
    }

    [Fact]
    public void CompleteWithErrors_WithNegativeRecordCount_ThrowsArgumentOutOfRange()
    {
        var log = CreateLog(ParseStatus.Parsing);
        var act = () => log.CompleteWithErrors(-1, "errors", DateTime.UtcNow, 100);
        act.Should().Throw<ArgumentOutOfRangeException>();
    }

    [Fact]
    public void CompleteWithErrors_WithNullErrors_ThrowsArgumentException()
    {
        var log = CreateLog(ParseStatus.Parsing);
        var act = () => log.CompleteWithErrors(10, null!, DateTime.UtcNow, 100);
        act.Should().Throw<ArgumentException>();
    }

    [Fact]
    public void CompleteWithErrors_WithNegativeDurationMs_ThrowsArgumentOutOfRange()
    {
        var log = CreateLog(ParseStatus.Parsing);
        var act = () => log.CompleteWithErrors(10, "errors", DateTime.UtcNow, -500);
        act.Should().Throw<ArgumentOutOfRangeException>();
    }

    // ── Constructor Defaults ──────────────────────────────────────────────────

    [Fact]
    public void NewLog_HasDefaultValues()
    {
        var log = new TransactionLog();
        log.ParseStatus.Should().Be(ParseStatus.Pending);
        log.RecordCount.Should().Be(0);
    }

    // ── Helpers ───────────────────────────────────────────────────────────────

    private static TransactionLog CreateLog(ParseStatus status = ParseStatus.Pending)
    {
        return new TransactionLog
        {
            UserId = Guid.NewGuid(),
            FileName = "statement.csv",
            StoredFileName = $"{Guid.NewGuid()}.csv",
            ContentType = "text/csv",
            FileSizeBytes = 5000,
            StoragePath = "/uploads/statements/",
            FileFormat = FileFormat.Csv,
            ParseStatus = status,
        };
    }
}
