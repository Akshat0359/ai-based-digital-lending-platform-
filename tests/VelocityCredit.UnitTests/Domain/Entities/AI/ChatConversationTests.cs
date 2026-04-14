using FluentAssertions;
using VelocityCredit.Domain.Entities.AI;
using VelocityCredit.Domain.Enums;
using Xunit;

namespace VelocityCredit.UnitTests.Domain.Entities.AI;

[Trait("Category", "Unit")]
[Trait("Feature", "AI")]
[Trait("Entity", "ChatConversation")]
public class ChatConversationTests
{
    // ── Create ────────────────────────────────────────────────────────────────

    [Fact]
    public void Create_SetsFieldsCorrectly()
    {
        var conversation = ChatConversation.Create("user-1", "Hello, how can I apply for a loan?");

        conversation.UserId.Should().Be("user-1");
        conversation.Title.Should().Be("Hello, how can I apply for a loan?");
        conversation.Status.Should().Be(ConversationStatus.Active);
        conversation.MessageCount.Should().Be(0);
        conversation.StartedAt.Should().BeCloseTo(
            DateTimeOffset.UtcNow, TimeSpan.FromSeconds(5));
    }

    [Fact]
    public void Create_TruncatesLongTitle()
    {
        var longMessage = new string('A', 200);
        var conversation = ChatConversation.Create("user-1", longMessage);

        conversation.Title.Should().HaveLength(100);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public void Create_WithBlankUserId_Throws(string userId)
    {
        var act = () => ChatConversation.Create(userId, "Hello");
        act.Should().Throw<ArgumentException>();
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public void Create_WithBlankMessage_Throws(string message)
    {
        var act = () => ChatConversation.Create("user-1", message);
        act.Should().Throw<ArgumentException>();
    }

    // ── RecordMessage ─────────────────────────────────────────────────────────

    [Fact]
    public void RecordMessage_IncrementsCountAndUpdatesTimestamp()
    {
        var conversation = ChatConversation.Create("user-1", "Hello");
        var beforeTime = DateTimeOffset.UtcNow;

        conversation.RecordMessage();

        conversation.MessageCount.Should().Be(1);
        conversation.LastMessageAt.Should().BeOnOrAfter(beforeTime);
    }

    [Fact]
    public void RecordMessage_CalledMultipleTimes_AccumulatesCount()
    {
        var conversation = ChatConversation.Create("user-1", "Hello");
        conversation.RecordMessage();
        conversation.RecordMessage();
        conversation.RecordMessage();

        conversation.MessageCount.Should().Be(3);
    }

    // ── CanAcceptMessage ──────────────────────────────────────────────────────

    [Fact]
    public void CanAcceptMessage_WhenBelowLimit_ReturnsTrue()
    {
        var conversation = ChatConversation.Create("user-1", "Hello");
        conversation.CanAcceptMessage().Should().BeTrue();
    }

    [Fact]
    public void CanAcceptMessage_WhenAtLimit_ReturnsFalse()
    {
        var conversation = ChatConversation.Create("user-1", "Hello");
        for (int i = 0; i < 100; i++)
            conversation.RecordMessage();

        conversation.CanAcceptMessage().Should().BeFalse();
    }

    [Fact]
    public void CanAcceptMessage_WithCustomLimit_RespectsLimit()
    {
        var conversation = ChatConversation.Create("user-1", "Hello");
        for (int i = 0; i < 5; i++)
            conversation.RecordMessage();

        conversation.CanAcceptMessage(maxMessages: 5).Should().BeFalse();
        conversation.CanAcceptMessage(maxMessages: 6).Should().BeTrue();
    }

    // ── Archive ───────────────────────────────────────────────────────────────

    [Fact]
    public void Archive_SetsStatusToArchived()
    {
        var conversation = ChatConversation.Create("user-1", "Hello");
        conversation.Archive();

        conversation.Status.Should().Be(ConversationStatus.Archived);
    }
}
