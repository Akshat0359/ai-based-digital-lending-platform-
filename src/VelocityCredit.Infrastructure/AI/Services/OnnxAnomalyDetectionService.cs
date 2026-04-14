using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Microsoft.ML.OnnxRuntime;
using Microsoft.ML.OnnxRuntime.Tensors;
using VelocityCredit.Application.Abstractions.AI;
using VelocityCredit.Domain.ValueObjects;
using VelocityCredit.Infrastructure.AI.Mappers;
using VelocityCredit.Infrastructure.Options;

namespace VelocityCredit.Infrastructure.AI.Services;

/// <summary>
/// ONNX-based anomaly detection service.
/// XGBoost binary classifier with Isolation Forest score as feature (Option A: iso_score=0).
/// Processes transactions in batch and returns per-transaction anomaly scores.
/// </summary>
public sealed class OnnxAnomalyDetectionService : IAnomalyDetectionService, IDisposable
{
    private readonly InferenceSession _session;
    private readonly AnomalyDetectionFeatureMapper _mapper;
    private readonly AnomalyDetectionOptions _options;
    private readonly ILogger<OnnxAnomalyDetectionService> _logger;
    private readonly string _inputName;

    public OnnxAnomalyDetectionService(
        IOptions<AiOptions> aiOptions,
        AnomalyDetectionFeatureMapper mapper,
        ILogger<OnnxAnomalyDetectionService> logger)
    {
        _mapper = mapper;
        _logger = logger;
        _options = aiOptions.Value.AnomalyDetection;

        var modelPath = OnnxModelPathResolver.Resolve(
            aiOptions.Value.ModelsPath, _options.ModelFileName);

        var sessionOptions = CreateSessionOptions();
        _session = new InferenceSession(modelPath, sessionOptions);
        _inputName = _session.InputMetadata.Keys.First();

        _logger.LogInformation(
            "Anomaly detection ONNX model loaded from {ModelPath}", modelPath);
    }

    /// <inheritdoc />
    public Task<AnomalyDetectionResult> DetectAnomaliesAsync(
        List<TransactionFeatures> transactions,
        CancellationToken cancellationToken = default)
    {
        if (transactions.Count == 0)
        {
            return Task.FromResult(new AnomalyDetectionResult([], 0, 0f));
        }

        var anomalies = new List<TransactionAnomaly>();

        for (var i = 0; i < transactions.Count; i++)
        {
            var featureVector = _mapper.Map(transactions[i]);
            var tensor = new DenseTensor<float>(
                featureVector, [1, AnomalyDetectionFeatureMapper.FeatureCount]);

            var inputs = new List<NamedOnnxValue>
            {
                NamedOnnxValue.CreateFromTensor(_inputName, tensor)
            };

            using var results = _session.Run(inputs);
            var (fraudProbability, isAnomaly) = ExtractResult(results);

            if (isAnomaly)
            {
                var reason = GenerateExplanation(transactions[i], fraudProbability);
                anomalies.Add(new TransactionAnomaly(
                    i, fraudProbability, true, reason));
            }
        }

        var anomalyRate = transactions.Count > 0
            ? (float)anomalies.Count / transactions.Count * 100f
            : 0f;

        _logger.LogDebug(
            "Anomaly detection: {AnomalyCount}/{Total} flagged ({Rate:F1}%)",
            anomalies.Count, transactions.Count, anomalyRate);

        return Task.FromResult(new AnomalyDetectionResult(
            anomalies, transactions.Count, anomalyRate));
    }

    private (float fraudProbability, bool isAnomaly) ExtractResult(
        IDisposableReadOnlyCollection<DisposableNamedOnnxValue> results)
    {
        var probResult = results.First(r => r.Name == "probabilities");
        var tensor = probResult.AsTensor<float>();
        var fraudProb = tensor[0, 1]; // P(fraud=1)
        return (fraudProb, fraudProb >= _options.AnomalyProbabilityThreshold);
    }

    /// <summary>
    /// Generates heuristic SHAP-proxy explanations from feature values.
    /// </summary>
    internal static string GenerateExplanation(
        TransactionFeatures txn, float fraudProbability)
    {
        var reasons = new List<string>();

        if (txn.AmountZScore > 2.0f)
            reasons.Add($"Unusually large transaction amount (₹{txn.Amount:N0})");

        if (txn.IsNight)
            reasons.Add($"Transaction at unusual time ({txn.Hour}:00, nighttime)");

        if (txn.TransactionCount24h > 20)
            reasons.Add($"High transaction frequency ({txn.TransactionCount24h} in 24h)");

        if (txn.Amount % 100 == 0 && txn.Amount > 10_000)
            reasons.Add($"Large round-number transaction (₹{txn.Amount:N0})");

        return reasons.Count > 0
            ? string.Join("; ", reasons)
            : $"Anomaly score {fraudProbability:F3} exceeds threshold";
    }

    private static SessionOptions CreateSessionOptions()
    {
        var opts = new SessionOptions
        {
            InterOpNumThreads = 1,
            IntraOpNumThreads = Environment.ProcessorCount,
            GraphOptimizationLevel = GraphOptimizationLevel.ORT_ENABLE_ALL
        };
        return opts;
    }

    public void Dispose() => _session.Dispose();
}
