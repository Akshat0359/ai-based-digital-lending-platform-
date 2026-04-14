using FluentAssertions;
using MediatR;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Logging;
using Moq;
using VelocityCredit.Api.Controllers;
using VelocityCredit.Application.AI.Queries.GetChatConversations;
using VelocityCredit.Application.AI.Queries.GetChatMessages;
using VelocityCredit.Application.AI.Queries.SendChatMessage;
using VelocityCredit.Application.Common;
using VelocityCredit.Contracts.AI;
using VelocityCredit.Contracts.Common;
using Xunit;

namespace VelocityCredit.UnitTests.Api.Controllers;

/// <summary>
/// Unit tests for <see cref="ChatbotController"/>.
/// Covers SendMessage, GetConversations, GetConversationMessages.
/// </summary>
public sealed class ChatbotControllerTests
{
    private readonly Mock<IMediator> _mediator = new();
    private readonly Mock<ILogger<ChatbotController>> _logger = new();
    private readonly ChatbotController _sut;

    public ChatbotControllerTests()
    {
        _sut = new ChatbotController(_mediator.Object, _logger.Object);
    }

    // ── SendMessage ───────────────────────────────────────────────────────────

    [Fact]
    public async Task SendMessage_WhenSucceeds_Returns200()
    {
        var dto = new ChatResponseDto
        {
            ConversationId = Guid.NewGuid(),
            Message = "Hello!"
        };
        _mediator.Setup(m => m.Send(It.IsAny<SendChatMessageQuery>(), It.IsAny<CancellationToken>()))
                 .ReturnsAsync(Result<ChatResponseDto>.Success(dto));

        var request = new ChatRequest { Message = "Hello" };
        var result = await _sut.SendMessage(request, CancellationToken.None);

        var ok = result.Should().BeOfType<OkObjectResult>().Subject;
        var body = ok.Value.Should().BeOfType<ApiResponse<ChatResponseDto>>().Subject;
        body.Success.Should().BeTrue();
        body.Data!.Message.Should().Be("Hello!");
    }

    [Fact]
    public async Task SendMessage_WhenFails_Returns400()
    {
        _mediator.Setup(m => m.Send(It.IsAny<SendChatMessageQuery>(), It.IsAny<CancellationToken>()))
                 .ReturnsAsync(Result<ChatResponseDto>.Failure("LLM unavailable."));

        var request = new ChatRequest { Message = "Hello" };
        var result = await _sut.SendMessage(request, CancellationToken.None);

        var bad = result.Should().BeOfType<BadRequestObjectResult>().Subject;
        var body = bad.Value.Should().BeOfType<ApiResponse<object>>().Subject;
        body.Success.Should().BeFalse();
    }

    // ── GetConversations ──────────────────────────────────────────────────────

    [Fact]
    public async Task GetConversations_Returns200()
    {
        var convos = new List<ChatConversationDto>
        {
            new() { Id = Guid.NewGuid(), Title = "Loan Q&A" }
        };
        _mediator.Setup(m => m.Send(It.IsAny<GetChatConversationsQuery>(), It.IsAny<CancellationToken>()))
                 .ReturnsAsync(convos);

        var result = await _sut.GetConversations();

        var ok = result.Should().BeOfType<OkObjectResult>().Subject;
        var body = ok.Value.Should().BeOfType<ApiResponse<List<ChatConversationDto>>>().Subject;
        body.Data.Should().HaveCount(1);
    }

    [Theory]
    [InlineData(0, 1)]
    [InlineData(-5, 1)]
    public async Task GetConversations_ClampsPageNumber(int rawPage, int expectedPage)
    {
        GetChatConversationsQuery? captured = null;
        _mediator.Setup(m => m.Send(It.IsAny<GetChatConversationsQuery>(), It.IsAny<CancellationToken>()))
                 .Callback<IRequest<List<ChatConversationDto>>, CancellationToken>((q, _) =>
                     captured = (GetChatConversationsQuery)q)
                 .ReturnsAsync([]);

        await _sut.GetConversations(page: rawPage);

        captured.Should().NotBeNull();
        captured!.Page.Should().Be(expectedPage);
    }

    // ── GetConversationMessages ───────────────────────────────────────────────

    [Fact]
    public async Task GetConversationMessages_Returns200()
    {
        var msgs = new List<ChatMessageDisplayDto>
        {
            new() { Id = Guid.NewGuid(), Role = "user", Content = "Hello" }
        };
        _mediator.Setup(m => m.Send(It.IsAny<GetChatMessagesQuery>(), It.IsAny<CancellationToken>()))
                 .ReturnsAsync(msgs);

        var result = await _sut.GetConversationMessages(Guid.NewGuid());

        var ok = result.Should().BeOfType<OkObjectResult>().Subject;
        var body = ok.Value.Should().BeOfType<ApiResponse<List<ChatMessageDisplayDto>>>().Subject;
        body.Data.Should().HaveCount(1);
    }

    [Theory]
    [InlineData(0, 1)]
    public async Task GetConversationMessages_ClampsPage(int rawPage, int expectedPage)
    {
        GetChatMessagesQuery? captured = null;
        _mediator.Setup(m => m.Send(It.IsAny<GetChatMessagesQuery>(), It.IsAny<CancellationToken>()))
                 .Callback<IRequest<List<ChatMessageDisplayDto>>, CancellationToken>((q, _) =>
                     captured = (GetChatMessagesQuery)q)
                 .ReturnsAsync([]);

        await _sut.GetConversationMessages(Guid.NewGuid(), page: rawPage);

        captured.Should().NotBeNull();
        captured!.Page.Should().Be(expectedPage);
    }
}
