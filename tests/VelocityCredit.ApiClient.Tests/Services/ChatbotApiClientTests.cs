using System.Text.Json;
using FluentAssertions;
using Microsoft.Extensions.Logging;
using Moq;
using RichardSzalay.MockHttp;
using VelocityCredit.ApiClient.Exceptions;
using VelocityCredit.ApiClient.Services;
using VelocityCredit.Contracts.AI;
using VelocityCredit.Contracts.Common;
using Xunit;

namespace VelocityCredit.ApiClient.Tests.Services;

public class ChatbotApiClientTests : IDisposable
{
    private readonly MockHttpMessageHandler _mockHttp;
    private readonly HttpClient _httpClient;
    private readonly Mock<ILogger<ChatbotApiClient>> _mockLogger;
    private readonly ChatbotApiClient _apiClient;

    public ChatbotApiClientTests()
    {
        _mockHttp = new MockHttpMessageHandler();
        _httpClient = _mockHttp.ToHttpClient();
        _httpClient.BaseAddress = new Uri("https://api.test.com");

        _mockLogger = new Mock<ILogger<ChatbotApiClient>>();
        _apiClient = new ChatbotApiClient(_httpClient, _mockLogger.Object);
    }

    public void Dispose()
    {
        _httpClient?.Dispose();
        _mockHttp?.Dispose();
        GC.SuppressFinalize(this);
    }

    // ── SendMessageAsync ──────────────────────────────────────────────────────

    [Fact]
    public async Task SendMessageAsync_ShouldReturnSuccess()
    {
        var dto = new ChatResponseDto
        {
            ConversationId = Guid.NewGuid(),
            Message = "Hello! I can help you."
        };
        var apiResponse = ApiResponse<ChatResponseDto>.Ok(dto);

        _mockHttp
            .When("https://api.test.com/api/v1/chatbot/message")
            .Respond("application/json", JsonSerializer.Serialize(apiResponse));

        var request = new ChatRequest { Message = "Hello" };
        var result = await _apiClient.SendMessageAsync(request);

        result.Success.Should().BeTrue();
        result.Data!.Message.Should().Be("Hello! I can help you.");
    }

    [Fact]
    public async Task SendMessageAsync_ShouldThrowOnBadRequest()
    {
        _mockHttp
            .When("https://api.test.com/api/v1/chatbot/message")
            .Respond(System.Net.HttpStatusCode.BadRequest, "application/json",
                JsonSerializer.Serialize(ApiResponse<object>.Fail("Empty message")));

        var request = new ChatRequest { Message = "" };

        await FluentActions.Invoking(() => _apiClient.SendMessageAsync(request))
            .Should().ThrowAsync<ValidationException>();
    }

    // ── GetConversationsAsync ─────────────────────────────────────────────────

    [Fact]
    public async Task GetConversationsAsync_ShouldReturnSuccess()
    {
        var convos = new List<ChatConversationDto>
        {
            new() { Id = Guid.NewGuid(), Title = "Loan Q&A" }
        };
        var apiResponse = ApiResponse<List<ChatConversationDto>>.Ok(convos);

        _mockHttp
            .When("https://api.test.com/api/v1/chatbot/conversations*")
            .Respond("application/json", JsonSerializer.Serialize(apiResponse));

        var result = await _apiClient.GetConversationsAsync();

        result.Success.Should().BeTrue();
        result.Data.Should().HaveCount(1);
    }

    [Fact]
    public async Task GetConversationsAsync_ShouldThrowOn401()
    {
        _mockHttp
            .When("https://api.test.com/api/v1/chatbot/conversations*")
            .Respond(System.Net.HttpStatusCode.Unauthorized, "application/json",
                JsonSerializer.Serialize(ApiResponse<object>.Fail("Unauthorized")));

        await FluentActions.Invoking(() => _apiClient.GetConversationsAsync())
            .Should().ThrowAsync<AuthorizationException>();
    }

    // ── GetConversationMessagesAsync ──────────────────────────────────────────

    [Fact]
    public async Task GetConversationMessagesAsync_ShouldReturnSuccess()
    {
        var convId = Guid.NewGuid();
        var msgs = new List<ChatMessageDisplayDto>
        {
            new() { Id = Guid.NewGuid(), Role = "user", Content = "Hello" }
        };
        var apiResponse = ApiResponse<List<ChatMessageDisplayDto>>.Ok(msgs);

        _mockHttp
            .When($"https://api.test.com/api/v1/chatbot/conversations/{convId}/messages*")
            .Respond("application/json", JsonSerializer.Serialize(apiResponse));

        var result = await _apiClient.GetConversationMessagesAsync(convId);

        result.Success.Should().BeTrue();
        result.Data.Should().HaveCount(1);
    }

    [Fact]
    public async Task GetConversationMessagesAsync_ShouldThrowOn404()
    {
        var convId = Guid.NewGuid();
        _mockHttp
            .When($"https://api.test.com/api/v1/chatbot/conversations/{convId}/messages*")
            .Respond(System.Net.HttpStatusCode.NotFound, "application/json",
                JsonSerializer.Serialize(ApiResponse<object>.Fail("Not found")));

        await FluentActions.Invoking(() =>
            _apiClient.GetConversationMessagesAsync(convId))
            .Should().ThrowAsync<ResourceNotFoundException>();
    }
}
