using FluentAssertions;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using VelocityCredit.Infrastructure.AI.Chatbot;
using VelocityCredit.Infrastructure.Options;
using Xunit;

namespace VelocityCredit.UnitTests.Infrastructure.AI.Chatbot;

[Trait("Category", "Unit")]
[Trait("Feature", "AI")]
[Trait("Component", "Chatbot")]
public class ChatbotServiceTests
{
    [Fact]
    public void KernelFactory_NoApiKey_ReportsNotConfigured()
    {
        var options = Options.Create(new AiOptions
        {
            Chatbot = new ChatbotOptions { Provider = "OpenAI", ApiKey = null }
        });

        var factory = new ChatbotKernelFactory(
            options, NullLogger<ChatbotKernelFactory>.Instance);

        factory.IsChatCompletionConfigured.Should().BeFalse();
    }

    [Fact]
    public void KernelFactory_WithApiKey_ReportsConfigured()
    {
        var options = Options.Create(new AiOptions
        {
            Chatbot = new ChatbotOptions { Provider = "OpenAI", ApiKey = "test-key" }
        });

        var factory = new ChatbotKernelFactory(
            options, NullLogger<ChatbotKernelFactory>.Instance);

        factory.IsChatCompletionConfigured.Should().BeTrue();
    }

    [Fact]
    public void KernelFactory_Ollama_ReportsConfigured()
    {
        var options = Options.Create(new AiOptions
        {
            Chatbot = new ChatbotOptions
            {
                Provider = "Ollama",
                OllamaEndpoint = "http://localhost:11434"
            }
        });

        var factory = new ChatbotKernelFactory(
            options, NullLogger<ChatbotKernelFactory>.Instance);

        factory.IsChatCompletionConfigured.Should().BeTrue();
    }

    [Fact]
    public async Task ChatService_NoApiKey_ReturnsFallbackNotTechnicalError()
    {
        var options = Options.Create(new AiOptions
        {
            Chatbot = new ChatbotOptions { Provider = "OpenAI", ApiKey = null }
        });

        var factory = new ChatbotKernelFactory(
            options, NullLogger<ChatbotKernelFactory>.Instance);
        var service = new SemanticKernelChatbotService(
            factory, options, NullLogger<SemanticKernelChatbotService>.Instance);

        var result = await service.ChatAsync("user-1", "What is CIBIL score?");

        // Should get a FAQ-based response, NOT "technical difficulties"
        result.Message.Should().NotContain("technical difficulties");
        result.ToolsUsed.Should().Contain("fallback_faq");
    }

    [Fact]
    public async Task ChatService_NoApiKey_LoanQuery_ReturnsFaqAnswer()
    {
        var options = Options.Create(new AiOptions
        {
            Chatbot = new ChatbotOptions { Provider = "OpenAI", ApiKey = null }
        });

        var factory = new ChatbotKernelFactory(
            options, NullLogger<ChatbotKernelFactory>.Instance);
        var service = new SemanticKernelChatbotService(
            factory, options, NullLogger<SemanticKernelChatbotService>.Instance);

        var result = await service.ChatAsync("user-1", "What documents do I need?");

        result.Message.Should().Contain("FAQ");
        result.ToolsUsed.Should().Contain("fallback_faq");
    }
}

