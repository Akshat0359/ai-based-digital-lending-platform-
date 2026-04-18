using System.Security.Cryptography;
using FluentAssertions;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Diagnostics.HealthChecks;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Moq;
using VelocityCredit.Application.Abstractions;
using VelocityCredit.Infrastructure.AI.Chatbot;
using VelocityCredit.Infrastructure.AI.Security;
using VelocityCredit.Infrastructure.HealthChecks;
using VelocityCredit.Infrastructure.Options;
using Xunit;

namespace VelocityCredit.UnitTests.Infrastructure.HealthChecks;

[Trait("Category", "Unit")]
[Trait("Feature", "AI")]
[Trait("Component", "HealthCheck")]
public class AiReadinessHealthCheckTests : IDisposable
{
    private readonly List<string> _tempDirs = new();

    [Fact]
    public async Task CheckHealth_WhenAllSignalsGood_ReturnsHealthy()
    {
        var registryDir = CreateRegistryWithAllModels();
        var options = Options.Create(new AiOptions
        {
            ModelsPath = registryDir,
            OpenAI = new OpenAiOptions { ApiKey = "sk-test" },
            Chatbot = new ChatbotOptions { Provider = "OpenAI", ModelId = "gpt-5.4-nano" }
        });

        var sut = CreateSut(options);

        var result = await sut.CheckHealthAsync(new HealthCheckContext());

        result.Status.Should().Be(HealthStatus.Healthy);
        result.Data.Should().ContainKey("onnxModels").WhoseValue.Should().Be("Verified");
        result.Data.Should().ContainKey("openAiApiKey").WhoseValue.Should().Be("Configured");
    }

    [Fact]
    public async Task CheckHealth_WhenOpenAiKeyMissing_ReturnsDegradedNotUnhealthy()
    {
        // The readiness doc explicitly requires Degraded (not Unhealthy) for a missing key.
        var registryDir = CreateRegistryWithAllModels();
        var options = Options.Create(new AiOptions
        {
            ModelsPath = registryDir,
            OpenAI = new OpenAiOptions { ApiKey = null },
            Chatbot = new ChatbotOptions { Provider = "OpenAI", ApiKey = null }
        });

        var sut = CreateSut(options);

        var result = await sut.CheckHealthAsync(new HealthCheckContext());

        result.Status.Should().Be(HealthStatus.Degraded);
        result.Data.Should().ContainKey("openAiApiKey").WhoseValue.Should().Be("Not configured");
        result.Description.Should().Contain("FAQ-only fallback");
    }

    [Fact]
    public async Task CheckHealth_WhenOllamaConfigured_TreatsMissingOpenAiKeyAsHealthy()
    {
        var registryDir = CreateRegistryWithAllModels();
        var options = Options.Create(new AiOptions
        {
            ModelsPath = registryDir,
            OpenAI = new OpenAiOptions { ApiKey = null },
            Chatbot = new ChatbotOptions
            {
                Provider = "Ollama",
                OllamaEndpoint = "http://localhost:11434",
                OllamaModel = "llama3.1:8b"
            }
        });

        var sut = CreateSut(options);

        var result = await sut.CheckHealthAsync(new HealthCheckContext());

        result.Status.Should().Be(HealthStatus.Healthy);
    }

    [Fact]
    public async Task CheckHealth_WhenOnnxModelsMissing_ReturnsDegraded()
    {
        var emptyDir = Path.Combine(Path.GetTempPath(), $"ai_rh_{Guid.NewGuid():N}");
        Directory.CreateDirectory(emptyDir);
        _tempDirs.Add(emptyDir);

        var options = Options.Create(new AiOptions
        {
            ModelsPath = emptyDir,
            OpenAI = new OpenAiOptions { ApiKey = "sk-test" },
            Chatbot = new ChatbotOptions { Provider = "OpenAI" }
        });

        var sut = CreateSut(options);

        var result = await sut.CheckHealthAsync(new HealthCheckContext());

        result.Status.Should().Be(HealthStatus.Degraded);
        result.Data.Should().ContainKey("onnxModels")
            .WhoseValue.Should().Be("Missing or tampered");
    }

    // ── Helpers ───────────────────────────────────────────────────────────

    private string CreateRegistryWithAllModels()
    {
        var dir = Path.Combine(Path.GetTempPath(), $"ai_rh_{Guid.NewGuid():N}");
        Directory.CreateDirectory(dir);
        _tempDirs.Add(dir);

        var defaults = new AiOptions();
        string[] files =
        [
            defaults.CreditScoring.ModelFileName,
            defaults.FinancialHealth.ModelFileName,
            defaults.AnomalyDetection.ModelFileName,
            defaults.LoanRecommendation.ModelFileName
        ];

        var models = new List<object>();
        foreach (var fn in files)
        {
            var path = Path.Combine(dir, fn);
            File.WriteAllText(path, $"content-{fn}");
            using var stream = File.OpenRead(path);
            var hash = Convert.ToHexStringLower(SHA256.HashData(stream));
            models.Add(new { id = fn, fileName = fn, sha256 = hash });
        }

        var json = System.Text.Json.JsonSerializer.Serialize(new { models });
        File.WriteAllText(Path.Combine(dir, "model_registry.json"), json);
        return dir;
    }

    private static AiReadinessHealthCheck CreateSut(IOptions<AiOptions> options)
    {
        var verifier = new ModelIntegrityVerifier(
            options, NullLogger<ModelIntegrityVerifier>.Instance);
        var cache = new ModelIntegrityCache(
            verifier, options, NullLogger<ModelIntegrityCache>.Instance);

        // The ChatbotKernelFactory only dereferences IUnitOfWork / ICurrentUser
        // when plugins invoke them at chat time — CreateKernel() just constructs
        // plugins, so Mock<>.Object is sufficient for the health check path.
        var services = new ServiceCollection();
        services.AddSingleton(options);
        services.AddSingleton(Mock.Of<IUnitOfWork>());
        services.AddSingleton(Mock.Of<ICurrentUser>());
        services.AddSingleton<Microsoft.Extensions.Logging.ILoggerFactory>(
            NullLoggerFactory.Instance);
        services.AddScoped<ChatbotKernelFactory>();

        var provider = services.BuildServiceProvider();

        return new AiReadinessHealthCheck(
            cache,
            options,
            provider,
            NullLogger<AiReadinessHealthCheck>.Instance);
    }

    public void Dispose()
    {
        foreach (var dir in _tempDirs)
        {
            try { Directory.Delete(dir, recursive: true); } catch { /* best effort */ }
        }
        GC.SuppressFinalize(this);
    }
}
