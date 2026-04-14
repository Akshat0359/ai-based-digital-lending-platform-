using FluentAssertions;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using VelocityCredit.Domain.Entities.AI;
using VelocityCredit.Domain.Enums;
using VelocityCredit.Domain.ValueObjects;
using VelocityCredit.Infrastructure.AI.Mappers;
using VelocityCredit.Infrastructure.AI.Services;
using VelocityCredit.Infrastructure.Options;
using Xunit;

namespace VelocityCredit.UnitTests.Infrastructure.AI.Services;

[Trait("Category", "Unit")]
[Trait("Feature", "AI")]
[Trait("Component", "OnnxService")]
public class OnnxAnomalyDetectionServiceTests : IDisposable
{
    private readonly OnnxAnomalyDetectionService _service;

    public OnnxAnomalyDetectionServiceTests()
    {
        var options = Options.Create(new AiOptions());
        _service = new OnnxAnomalyDetectionService(
            options,
            new AnomalyDetectionFeatureMapper(),
            NullLogger<OnnxAnomalyDetectionService>.Instance);
    }

    [Fact]
    public async Task DetectAnomalies_EmptyList_ReturnsEmptyResult()
    {
        var result = await _service.DetectAnomaliesAsync([]);

        result.Anomalies.Should().BeEmpty();
        result.TotalTransactionsAnalyzed.Should().Be(0);
        result.AnomalyRate.Should().Be(0f);
    }

    [Fact]
    public async Task DetectAnomalies_NormalTransaction_ReturnsValidResult()
    {
        var transactions = new List<TransactionFeatures>
        {
            CreateNormalTransaction()
        };

        var result = await _service.DetectAnomaliesAsync(transactions);

        result.TotalTransactionsAnalyzed.Should().Be(1);
        result.AnomalyRate.Should().BeInRange(0f, 100f);
    }

    [Fact]
    public async Task DetectAnomalies_MultipleTransactions_ProcessesAll()
    {
        var transactions = new List<TransactionFeatures>
        {
            CreateNormalTransaction(),
            CreateSuspiciousTransaction(),
            CreateNormalTransaction()
        };

        var result = await _service.DetectAnomaliesAsync(transactions);
        result.TotalTransactionsAnalyzed.Should().Be(3);
    }

    [Fact]
    public async Task DetectAnomalies_AnomalyFound_HasReasonExplanation()
    {
        var transactions = new List<TransactionFeatures>
        {
            CreateSuspiciousTransaction()
        };

        var result = await _service.DetectAnomaliesAsync(transactions);

        foreach (var anomaly in result.Anomalies)
        {
            anomaly.Reason.Should().NotBeNullOrEmpty();
            anomaly.IsAnomaly.Should().BeTrue();
            // AnomalyScore is IF-style: ≤ 0 means flagged anomaly
            anomaly.AnomalyScore.Should().BeLessThanOrEqualTo(0f);
        }
    }

    // ── ConvertToAnomalyScore ─────────────────────────────────────────────────

    [Theory]
    [InlineData(0.5f, 0.0f)]     // Threshold boundary → exactly 0
    [InlineData(0.75f, -0.5f)]   // → -0.5 (High severity threshold)
    [InlineData(1.0f, -1.0f)]    // Maximum fraud → -1.0
    [InlineData(0.6f, -0.2f)]    // Moderate probability
    public void ConvertToAnomalyScore_MapsCorrectly(float fraudProb, float expected)
    {
        OnnxAnomalyDetectionService.ConvertToAnomalyScore(fraudProb)
            .Should().BeApproximately(expected, 0.001f);
    }

    [Fact]
    public void ConvertToAnomalyScore_AlignWithAlertSeverityThresholds()
    {
        // High severity: score < -0.5 ← fraudProb > 0.75
        var highScore = OnnxAnomalyDetectionService.ConvertToAnomalyScore(0.85f);
        AnomalyAlert.DeriveSeverity(highScore).Should().Be(AlertSeverity.High);

        // Medium severity: -0.5 <= score < 0 ← 0.5 < fraudProb <= 0.75
        var mediumScore = OnnxAnomalyDetectionService.ConvertToAnomalyScore(0.65f);
        AnomalyAlert.DeriveSeverity(mediumScore).Should().Be(AlertSeverity.Medium);

        // Low severity: score >= 0 ← fraudProb <= 0.5
        var lowScore = OnnxAnomalyDetectionService.ConvertToAnomalyScore(0.45f);
        AnomalyAlert.DeriveSeverity(lowScore).Should().Be(AlertSeverity.Low);
    }

    // ── GenerateExplanation ───────────────────────────────────────────────────

    [Fact]
    public void GenerateExplanation_HighAmount_ExplainsAmount()
    {
        var txn = new TransactionFeatures(
            50_000m, 3.0f, 14, 2, false, 5, 0, 365);
        var reason = OnnxAnomalyDetectionService.GenerateExplanation(txn, 0.8f);
        reason.Should().Contain("Unusually large");
    }

    [Fact]
    public void GenerateExplanation_NightTransaction_ExplainsTime()
    {
        var txn = new TransactionFeatures(
            1000m, 0.5f, 2, 2, true, 5, 0, 365);
        var reason = OnnxAnomalyDetectionService.GenerateExplanation(txn, 0.8f);
        reason.Should().Contain("nighttime");
    }

    [Fact]
    public void GenerateExplanation_HighFrequency_ExplainsCount()
    {
        var txn = new TransactionFeatures(
            1000m, 0.5f, 14, 2, false, 25, 0, 365);
        var reason = OnnxAnomalyDetectionService.GenerateExplanation(txn, 0.8f);
        reason.Should().Contain("High transaction frequency");
    }

    private static TransactionFeatures CreateNormalTransaction() => new(
        Amount: 2500m,
        AmountZScore: 0.3f,
        Hour: 14,
        DayOfWeek: 2,
        IsNight: false,
        TransactionCount24h: 3,
        ChannelEncoded: 0,   // UPI
        DaysSinceFirstTransaction: 365);

    private static TransactionFeatures CreateSuspiciousTransaction() => new(
        Amount: 100_000m,
        AmountZScore: 5.0f,
        Hour: 3,
        DayOfWeek: 6,
        IsNight: true,
        TransactionCount24h: 30,
        ChannelEncoded: 4,  // Card
        DaysSinceFirstTransaction: 5);

    public void Dispose() => _service.Dispose();
}
