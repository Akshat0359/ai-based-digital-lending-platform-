using FluentAssertions;
using Moq;
using VelocityCredit.Application.Abstractions;
using VelocityCredit.Application.Abstractions.Repositories.Lending;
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
            options,
            Mock.Of<ILoanProductRepository>(),
            Mock.Of<IBorrowerRepository>(),
            Mock.Of<ICurrentUser>(),
            NullLoggerFactory.Instance);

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
            options,
            Mock.Of<ILoanProductRepository>(),
            Mock.Of<IBorrowerRepository>(),
            Mock.Of<ICurrentUser>(),
            NullLoggerFactory.Instance);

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
            options,
            Mock.Of<ILoanProductRepository>(),
            Mock.Of<IBorrowerRepository>(),
            Mock.Of<ICurrentUser>(),
            NullLoggerFactory.Instance);

        factory.IsChatCompletionConfigured.Should().BeTrue();
    }

    [Fact]
    public void KernelFactory_SharedOpenAiKey_ReportsConfigured()
    {
        // New behavior: when the chatbot-specific key is missing but the
        // shared AI:OpenAI:ApiKey is set, the factory should still report
        // "configured" so the chatbot uses the shared credential.
        var options = Options.Create(new AiOptions
        {
            Chatbot = new ChatbotOptions { Provider = "OpenAI", ApiKey = null },
            OpenAI = new OpenAiOptions { ApiKey = "sk-shared-key" }
        });

        var factory = new ChatbotKernelFactory(
            options,
            Mock.Of<ILoanProductRepository>(),
            Mock.Of<IBorrowerRepository>(),
            Mock.Of<ICurrentUser>(),
            NullLoggerFactory.Instance);

        factory.IsChatCompletionConfigured.Should().BeTrue();
    }

    [Fact]
    public void ChatbotOptions_DefaultModelId_IsGpt54Nano()
    {
        // Regression guard for GAP_04 §2.2 — default must be gpt-5.4-nano.
        var defaults = new ChatbotOptions();

        defaults.ModelId.Should().Be("gpt-5.4-nano");
    }

    [Fact]
    public async Task ChatService_NoApiKey_ReturnsFallbackNotTechnicalError()
    {
        var options = Options.Create(new AiOptions
        {
            Chatbot = new ChatbotOptions { Provider = "OpenAI", ApiKey = null }
        });

        var factory = new ChatbotKernelFactory(
            options,
            Mock.Of<ILoanProductRepository>(),
            Mock.Of<IBorrowerRepository>(),
            Mock.Of<ICurrentUser>(),
            NullLoggerFactory.Instance);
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
            options,
            Mock.Of<ILoanProductRepository>(),
            Mock.Of<IBorrowerRepository>(),
            Mock.Of<ICurrentUser>(),
            NullLoggerFactory.Instance);
        var service = new SemanticKernelChatbotService(
            factory, options, NullLogger<SemanticKernelChatbotService>.Instance);

        var result = await service.ChatAsync("user-1", "What documents do I need?");

        result.Message.Should().Contain("FAQ");
        result.ToolsUsed.Should().Contain("fallback_faq");
    }
}

