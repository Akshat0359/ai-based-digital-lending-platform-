using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Bunit;
using FluentAssertions;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.Extensions.DependencyInjection;
using Moq;
using VelocityCredit.ApiClient.Services;
using VelocityCredit.Contracts.AI;
using VelocityCredit.Contracts.Common;
using VelocityCredit.Ui.Pages;
using VelocityCredit.Ui.Tests.TestInfrastructure;
using Xunit;

namespace VelocityCredit.Ui.Tests.Pages;

/// <summary>
/// Unit tests for the <see cref="ChatbotPage"/> page code-behind.
/// Verifies conversation loading, message sending, and keyboard handling.
/// </summary>
public sealed class ChatbotPageTests : IDisposable
{
    private readonly TestContext _ctx;
    private readonly Mock<IChatbotApiClient> _chatbotApiMock;
    private static readonly Guid TestConversationId = Guid.NewGuid();

    public ChatbotPageTests()
    {
        _ctx = UiTestContextFactory.Create();
        _chatbotApiMock = new Mock<IChatbotApiClient>();
        _ctx.Services.AddSingleton(_chatbotApiMock.Object);
        UiTestContextFactory.SetAuthenticatedUser(_ctx, "test-user");
    }

    public void Dispose() => _ctx.Dispose();

    // ── Helpers ───────────────────────────────────────────────────────────

    private void SetupConversations(List<ChatConversationDto>? conversations = null)
    {
        var convos = conversations ?? [
            new ChatConversationDto
            {
                Id = TestConversationId,
                Title = "Loan Q&A",
                StartedAt = DateTimeOffset.UtcNow.AddHours(-2),
                LastMessageAt = DateTimeOffset.UtcNow,
                MessageCount = 5
            }
        ];

        _chatbotApiMock
            .Setup(x => x.GetConversationsAsync(It.IsAny<int>(), It.IsAny<int>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(ApiResponse<List<ChatConversationDto>>.Ok(convos));
    }

    private void SetupMessages(Guid conversationId)
    {
        var messages = new List<ChatMessageDisplayDto>
        {
            new()
            {
                Id = Guid.NewGuid(), Role = "assistant",
                Content = "Welcome! How can I help?",
                SentAt = DateTimeOffset.UtcNow.AddMinutes(-5)
            },
            new()
            {
                Id = Guid.NewGuid(), Role = "user",
                Content = "What loans do you offer?",
                SentAt = DateTimeOffset.UtcNow.AddMinutes(-3)
            }
        };

        _chatbotApiMock
            .Setup(x => x.GetConversationMessagesAsync(conversationId, It.IsAny<int>(), It.IsAny<int>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(ApiResponse<List<ChatMessageDisplayDto>>.Ok(messages));
    }

    private void SetupSendMessage()
    {
        _chatbotApiMock
            .Setup(x => x.SendMessageAsync(It.IsAny<ChatRequest>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(ApiResponse<ChatResponseDto>.Ok(new ChatResponseDto
            {
                ConversationId = TestConversationId,
                Message = "We offer Personal Loans from ₹50,000.",
                ToolsUsed = ["get_loan_products"],
                Timestamp = DateTimeOffset.UtcNow
            }));
    }

    // ── Tests ─────────────────────────────────────────────────────────────

    [Fact]
    public void ChatbotPage_OnInit_LoadsConversations()
    {
        SetupConversations();
        SetupMessages(TestConversationId);
        _ctx.RenderComponent<ChatbotPage>();

        _chatbotApiMock.Verify(
            x => x.GetConversationsAsync(It.IsAny<int>(), It.IsAny<int>(), It.IsAny<CancellationToken>()),
            Times.Once);
    }

    [Fact]
    public void ChatbotPage_OnSuccess_ShowsConversationTitle()
    {
        SetupConversations();
        SetupMessages(TestConversationId);
        var cut = _ctx.RenderComponent<ChatbotPage>();

        cut.Markup.Should().Contain("Loan Q&amp;A");
    }

    [Fact]
    public void ChatbotPage_EmptyConversations_ShowsEmptyMessage()
    {
        SetupConversations([]);
        var cut = _ctx.RenderComponent<ChatbotPage>();

        cut.Markup.Should().Contain("No conversations yet");
    }

    [Fact]
    public void ChatbotPage_OnException_ShowsErrorMessage()
    {
        _chatbotApiMock
            .Setup(x => x.GetConversationsAsync(It.IsAny<int>(), It.IsAny<int>(), It.IsAny<CancellationToken>()))
            .ThrowsAsync(new InvalidOperationException("Connection failed"));

        var cut = _ctx.RenderComponent<ChatbotPage>();

        cut.Markup.Should().Contain("Connection failed");
    }

    [Fact]
    public void ChatbotPage_WelcomeScreen_ShowsWhenNoMessages()
    {
        SetupConversations([]);
        var cut = _ctx.RenderComponent<ChatbotPage>();

        cut.Markup.Should().Contain("VeloBot");
    }

    [Fact]
    public void ChatbotPage_StartNewConversation_ClearsMessages()
    {
        SetupConversations();
        SetupMessages(TestConversationId);
        var cut = _ctx.RenderComponent<ChatbotPage>();

        // Invoke StartNewConversation via reflection (internal method)
        var method = typeof(ChatbotPage).GetMethod(
            "StartNewConversation",
            System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.Public);
        method.Should().NotBeNull();
        method!.Invoke(cut.Instance, null);
        cut.Render();

        // Verify welcome screen shows
        cut.Markup.Should().Contain("VeloBot");
    }

    [Fact]
    public async Task ChatbotPage_HandleKeyPress_EnterWithEmptyMessage_DoesNotSend()
    {
        SetupConversations([]);
        SetupSendMessage();
        var cut = _ctx.RenderComponent<ChatbotPage>();

        // Invoke HandleKeyPress via reflection (internal method)
        var method = typeof(ChatbotPage).GetMethod(
            "HandleKeyPress",
            System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.Public);
        method.Should().NotBeNull();
        var enterEvent = new KeyboardEventArgs { Key = "Enter", ShiftKey = false };
        var task = (Task)method!.Invoke(cut.Instance, [enterEvent])!;
        await task;

        // With empty message, send should be a no-op
        _chatbotApiMock.Verify(
            x => x.SendMessageAsync(It.IsAny<ChatRequest>(), It.IsAny<CancellationToken>()),
            Times.Never);
    }

    [Fact]
    public async Task ChatbotPage_SelectConversation_LoadsMessages()
    {
        SetupConversations();
        SetupMessages(TestConversationId);

        var cut = _ctx.RenderComponent<ChatbotPage>();

        // First conversation is auto-selected
        _chatbotApiMock.Verify(
            x => x.GetConversationMessagesAsync(TestConversationId, It.IsAny<int>(), It.IsAny<int>(), It.IsAny<CancellationToken>()),
            Times.Once);
    }

    [Fact]
    public async Task ChatbotPage_SendMessage_WhileAlreadySending_IsIgnored()
    {
        SetupConversations([]);

        // Set up a slow send to allow re-entry attempts
        var tcs = new TaskCompletionSource<ApiResponse<ChatResponseDto>>();
        _chatbotApiMock
            .Setup(x => x.SendMessageAsync(It.IsAny<ChatRequest>(), It.IsAny<CancellationToken>()))
            .Returns(tcs.Task);

        var cut = _ctx.RenderComponent<ChatbotPage>();

        // Set messageText via reflection
        var field = typeof(ChatbotPage).GetField(
            "messageText",
            System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
        field.Should().NotBeNull();
        field!.SetValue(cut.Instance, "First message");

        // Start first send (will block on tcs)
        var sendMethod = typeof(ChatbotPage).GetMethod(
            "SendMessageAsync",
            System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.Public);
        sendMethod.Should().NotBeNull();
        var firstSend = (Task)sendMethod!.Invoke(cut.Instance, null)!;

        // Set messageText again and attempt second send
        field.SetValue(cut.Instance, "Second message");
        var secondSend = (Task)sendMethod.Invoke(cut.Instance, null)!;
        await secondSend; // second should return immediately due to re-entry guard

        // Complete the first send
        tcs.SetResult(ApiResponse<ChatResponseDto>.Ok(new ChatResponseDto
        {
            ConversationId = TestConversationId,
            Message = "Reply",
            Timestamp = DateTimeOffset.UtcNow
        }));
        await firstSend;

        // SendMessageAsync should have been called only once despite two invocations
        _chatbotApiMock.Verify(
            x => x.SendMessageAsync(It.IsAny<ChatRequest>(), It.IsAny<CancellationToken>()),
            Times.Once);
    }
}
