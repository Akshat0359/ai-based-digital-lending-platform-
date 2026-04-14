using FluentAssertions;
using VelocityCredit.Domain.Entities.AI;
using VelocityCredit.Domain.Enums;
using Xunit;

namespace VelocityCredit.UnitTests.Domain.Entities.AI;

[Trait("Category", "Unit")]
[Trait("Feature", "AI")]
[Trait("Entity", "ChatMessage")]
public class ChatMessageTests
{
    // ── CreateUserMessage ─────────────────────────────────────────────────────

    [Fact]
    public void CreateUserMessage_SetsFieldsCorrectly()
    {
        var conversationId = Guid.NewGuid();
        var message = ChatMessage.CreateUserMessage(conversationId, "What is my CIBIL score?");

        message.ConversationId.Should().Be(conversationId);
        message.Role.Should().Be(ChatRole.User);
        message.Content.Should().Be("What is my CIBIL score?");
        message.SentAt.Should().BeCloseTo(DateTimeOffset.UtcNow, TimeSpan.FromSeconds(5));
        message.ToolsUsed.Should().BeNull();
        message.TokensUsed.Should().BeNull();
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public void CreateUserMessage_WithBlankContent_Throws(string content)
    {
        var act = () => ChatMessage.CreateUserMessage(Guid.NewGuid(), content);
        act.Should().Throw<ArgumentException>();
    }

    [Fact]
    public void CreateUserMessage_ExceedingMaxLength_Throws()
    {
        var longContent = new string('A', ChatMessage.MaxUserContentLength + 1);
        var act = () => ChatMessage.CreateUserMessage(Guid.NewGuid(), longContent);
        act.Should().Throw<ArgumentException>()
            .WithMessage("*4000*");
    }

    [Fact]
    public void CreateUserMessage_AtMaxLength_Succeeds()
    {
        var content = new string('A', ChatMessage.MaxUserContentLength);
        var message = ChatMessage.CreateUserMessage(Guid.NewGuid(), content);
        message.Content.Length.Should().Be(ChatMessage.MaxUserContentLength);
    }

    // ── CreateAssistantMessage ────────────────────────────────────────────────

    [Fact]
    public void CreateAssistantMessage_SetsFieldsCorrectly()
    {
        var conversationId = Guid.NewGuid();
        var message = ChatMessage.CreateAssistantMessage(
            conversationId, "Your CIBIL score is 720.", "[\"check_cibil\"]", 150);

        message.ConversationId.Should().Be(conversationId);
        message.Role.Should().Be(ChatRole.Assistant);
        message.Content.Should().Be("Your CIBIL score is 720.");
        message.ToolsUsed.Should().Be("[\"check_cibil\"]");
        message.TokensUsed.Should().Be(150);
    }

    [Fact]
    public void CreateAssistantMessage_WithoutOptionalParams_SetsNulls()
    {
        var conversationId = Guid.NewGuid();
        var message = ChatMessage.CreateAssistantMessage(conversationId, "Hello!");

        message.ToolsUsed.Should().BeNull();
        message.TokensUsed.Should().BeNull();
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public void CreateAssistantMessage_WithBlankContent_Throws(string content)
    {
        var act = () => ChatMessage.CreateAssistantMessage(Guid.NewGuid(), content);
        act.Should().Throw<ArgumentException>();
    }

    [Fact]
    public void CreateAssistantMessage_ExceedingMaxLength_Throws()
    {
        var longContent = new string('A', ChatMessage.MaxAssistantContentLength + 1);
        var act = () => ChatMessage.CreateAssistantMessage(Guid.NewGuid(), longContent);
        act.Should().Throw<ArgumentException>()
            .WithMessage("*8000*");
    }

    [Fact]
    public void CreateAssistantMessage_AtMaxLength_Succeeds()
    {
        var content = new string('A', ChatMessage.MaxAssistantContentLength);
        var message = ChatMessage.CreateAssistantMessage(Guid.NewGuid(), content);
        message.Content.Length.Should().Be(ChatMessage.MaxAssistantContentLength);
    }
}
