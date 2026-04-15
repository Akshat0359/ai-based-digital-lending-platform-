using System.Security.Cryptography;
using System.Text.Json;
using FluentAssertions;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Moq;
using VelocityCredit.Application.Abstractions.AI;
using VelocityCredit.Domain.ValueObjects;
using VelocityCredit.Infrastructure.AI.Security;
using VelocityCredit.Infrastructure.AI.Services;
using VelocityCredit.Infrastructure.Options;
using Xunit;

namespace VelocityCredit.UnitTests.Infrastructure.AI.Services;

[Trait("Category", "Unit")]
[Trait("Feature", "AI")]
[Trait("Component", "Warmup")]
public class AiModelWarmupServiceTests : IDisposable
{
    private readonly string _tempDir;
    private readonly Mock<ICreditScoringService> _creditScoringMock;
    private readonly Mock<ILoanRecommendationService> _loanRecommendationMock;
    private readonly Mock<IAnomalyDetectionService> _anomalyDetectionMock;
    private readonly Mock<IFinancialHealthService> _financialHealthMock;
    private readonly AiModelWarmupService _sut;

    public AiModelWarmupServiceTests()
    {
        _tempDir = Path.Combine(Path.GetTempPath(), $"warmup_test_{Guid.NewGuid():N}");
        Directory.CreateDirectory(_tempDir);

        CreateModelRegistryWithDummyFiles();

        var aiOptions = Options.Create(new AiOptions { ModelsPath = _tempDir });
        var verifier = new ModelIntegrityVerifier(
            aiOptions, NullLogger<ModelIntegrityVerifier>.Instance);

        _creditScoringMock = new Mock<ICreditScoringService>();
        _loanRecommendationMock = new Mock<ILoanRecommendationService>();
        _anomalyDetectionMock = new Mock<IAnomalyDetectionService>();
        _financialHealthMock = new Mock<IFinancialHealthService>();

        SetupDefaultServiceReturns();

        var services = new ServiceCollection();
        services.AddSingleton(verifier);
        services.AddSingleton(_creditScoringMock.Object);
        services.AddSingleton(_loanRecommendationMock.Object);
        services.AddSingleton(_anomalyDetectionMock.Object);
        services.AddSingleton(_financialHealthMock.Object);

        _sut = new AiModelWarmupService(
            services.BuildServiceProvider(),
            NullLogger<AiModelWarmupService>.Instance);
    }

    // ──────────────────────────────────────────────────────────────────
    //  StartAsync — model integrity verification is exercised
    // ──────────────────────────────────────────────────────────────────

    [Fact]
    public async Task StartAsync_VerifiesModelIntegrity()
    {
        // Act — if VerifyAllModels fails the whole call throws
        var act = () => _sut.StartAsync(CancellationToken.None);

        // Assert — no exception means the verifier ran successfully
        await act.Should().NotThrowAsync();
    }

    // ──────────────────────────────────────────────────────────────────
    //  StartAsync — all 4 models are warmed
    // ──────────────────────────────────────────────────────────────────

    [Fact]
    public async Task StartAsync_WarmsAllModels()
    {
        // Act
        await _sut.StartAsync(CancellationToken.None);

        // Assert
        _creditScoringMock.Verify(
            s => s.PredictDefaultProbabilityAsync(
                It.IsAny<CreditScoringFeatures>(),
                It.IsAny<CancellationToken>()),
            Times.Once);

        _loanRecommendationMock.Verify(
            s => s.RecommendAsync(
                It.IsAny<LoanRecommendationFeatures>(),
                It.IsAny<CancellationToken>()),
            Times.Once);

        _anomalyDetectionMock.Verify(
            s => s.DetectAnomaliesAsync(
                It.IsAny<List<TransactionFeatures>>(),
                It.IsAny<CancellationToken>()),
            Times.Once);

        _financialHealthMock.Verify(
            s => s.ClassifyHealthAsync(
                It.IsAny<FinancialHealthFeatures>(),
                It.IsAny<CancellationToken>()),
            Times.Once);
    }

    // ──────────────────────────────────────────────────────────────────
    //  StartAsync — continues when one model fails
    // ──────────────────────────────────────────────────────────────────

    [Fact]
    public async Task StartAsync_ContinuesWhenOneModelFails()
    {
        // Arrange — credit scoring throws during warmup
        _creditScoringMock
            .Setup(s => s.PredictDefaultProbabilityAsync(
                It.IsAny<CreditScoringFeatures>(),
                It.IsAny<CancellationToken>()))
            .ThrowsAsync(new InvalidOperationException("Model session failed"));

        // Act — should not propagate the exception
        var act = () => _sut.StartAsync(CancellationToken.None);
        await act.Should().NotThrowAsync();

        // Assert — remaining models should still be warmed
        _loanRecommendationMock.Verify(
            s => s.RecommendAsync(
                It.IsAny<LoanRecommendationFeatures>(),
                It.IsAny<CancellationToken>()),
            Times.Once);

        _anomalyDetectionMock.Verify(
            s => s.DetectAnomaliesAsync(
                It.IsAny<List<TransactionFeatures>>(),
                It.IsAny<CancellationToken>()),
            Times.Once);

        _financialHealthMock.Verify(
            s => s.ClassifyHealthAsync(
                It.IsAny<FinancialHealthFeatures>(),
                It.IsAny<CancellationToken>()),
            Times.Once);
    }

    // ──────────────────────────────────────────────────────────────────
    //  StopAsync — completes successfully
    // ──────────────────────────────────────────────────────────────────

    [Fact]
    public async Task StopAsync_CompletesSuccessfully()
    {
        // Act
        var act = () => _sut.StopAsync(CancellationToken.None);

        // Assert
        await act.Should().NotThrowAsync();
    }

    // ──────────────────────────────────────────────────────────────────
    //  StartAsync — propagates cancellation
    // ──────────────────────────────────────────────────────────────────

    [Fact]
    public async Task StartAsync_PropagatesCancellation_When_TokenIsCancelled()
    {
        // Arrange — credit scoring throws OperationCanceledException (simulating cancellation)
        _creditScoringMock
            .Setup(s => s.PredictDefaultProbabilityAsync(
                It.IsAny<CreditScoringFeatures>(),
                It.IsAny<CancellationToken>()))
            .ThrowsAsync(new OperationCanceledException("Startup cancelled"));

        // Act
        var act = () => _sut.StartAsync(CancellationToken.None);

        // Assert — cancellation should NOT be swallowed
        await act.Should().ThrowAsync<OperationCanceledException>();
    }

    // ──────────────────────────────────────────────────────────────────
    //  Helpers
    // ──────────────────────────────────────────────────────────────────

    private void CreateModelRegistryWithDummyFiles()
    {
        string[] fileNames =
        [
            "credit_scoring_v1.onnx",
            "financial_health_v3_rf_processed_input.onnx",
            "anomaly_detection_v1.onnx",
            "loan_recommendation_v1.onnx"
        ];

        var models = new List<object>();

        foreach (var fileName in fileNames)
        {
            var filePath = Path.Combine(_tempDir, fileName);
            File.WriteAllText(filePath, $"dummy-{fileName}");

            using var stream = File.OpenRead(filePath);
            var hash = Convert.ToHexStringLower(SHA256.HashData(stream));

            models.Add(new { id = fileName, fileName, sha256 = hash });
        }

        var registry = new { models };
        var json = JsonSerializer.Serialize(registry);
        File.WriteAllText(Path.Combine(_tempDir, "model_registry.json"), json);
    }

    private void SetupDefaultServiceReturns()
    {
        _creditScoringMock
            .Setup(s => s.PredictDefaultProbabilityAsync(
                It.IsAny<CreditScoringFeatures>(),
                It.IsAny<CancellationToken>()))
            .ReturnsAsync(new CreditScoreResult(0.1m, new Dictionary<string, float>()));

        _loanRecommendationMock
            .Setup(s => s.RecommendAsync(
                It.IsAny<LoanRecommendationFeatures>(),
                It.IsAny<CancellationToken>()))
            .ReturnsAsync(new LoanRecommendationResult([]));

        _anomalyDetectionMock
            .Setup(s => s.DetectAnomaliesAsync(
                It.IsAny<List<TransactionFeatures>>(),
                It.IsAny<CancellationToken>()))
            .ReturnsAsync(new AnomalyDetectionResult([], 0, 0f));

        _financialHealthMock
            .Setup(s => s.ClassifyHealthAsync(
                It.IsAny<FinancialHealthFeatures>(),
                It.IsAny<CancellationToken>()))
            .ReturnsAsync(new FinancialHealthResult(0.05f, []));
    }

    public void Dispose()
    {
        try
        {
            if (Directory.Exists(_tempDir))
                Directory.Delete(_tempDir, recursive: true);
        }
        catch
        {
            // Best-effort cleanup; CI runners will reclaim disk.
        }
    }
}
