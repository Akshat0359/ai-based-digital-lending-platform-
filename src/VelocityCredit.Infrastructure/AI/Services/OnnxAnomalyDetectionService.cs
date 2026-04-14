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
/// Processes transactions in a single batched ONNX inference call.
/// Converts P(fraud) to IF-style anomaly scores for downstream severity derivation.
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
            return Task.FromResult(new AnomalyDetectionResult([], 0, 0f));

        var featureCount = AnomalyDetectionFeatureMapper.FeatureCount;
        var batchData = new float[transactions.Count * featureCount];

        for (var i = 0; i < transactions.Count; i++)
        {
            var featureVector = _mapper.Map(transactions[i]);
            Array.Copy(featureVector, 0, batchData, i * featureCount, featureCount);
        }

        var tensor = new DenseTensor<float>(
            batchData, [transactions.Count, featureCount]);

        var inputs = new List<NamedOnnxValue>
        {
            NamedOnnxValue.CreateFromTensor(_inputName, tensor)
        };

        using var results = _session.Run(inputs);
        var probabilities = ExtractBatchProbabilities(results, transactions.Count);

        var anomalies = new List<TransactionAnomaly>();
        for (var i = 0; i < transactions.Count; i++)
        {
            var fraudProb = probabilities[i];
            if (fraudProb < _options.AnomalyProbabilityThreshold)
                continue;

            var anomalyScore = ConvertToAnomalyScore(fraudProb);
            var reason = GenerateExplanation(transactions[i], fraudProb);
            anomalies.Add(new TransactionAnomaly(i, anomalyScore, true, reason));
        }

        var anomalyRate = (float)anomalies.Count / transactions.Count * 100f;

        _logger.LogDebug(
            "Anomaly detection: {AnomalyCount}/{Total} flagged ({Rate:F1}%)",
            anomalies.Count, transactions.Count, anomalyRate);

        return Task.FromResult(new AnomalyDetectionResult(
            anomalies, transactions.Count, anomalyRate));
    }

    /// <summary>
    /// Extracts P(fraud=1) for each row from the batched XGBoost output tensor.
    /// Output shape: [batch_size, 2] where column 1 = P(fraud=1).
    /// </summary>
    private static float[] ExtractBatchProbabilities(
        IDisposableReadOnlyCollection<DisposableNamedOnnxValue> results, int batchSize)
    {
        var probResult = results.First(r => r.Name == "probabilities");
        var outputTensor = probResult.AsTensor<float>();
        var probs = new float[batchSize];

        for (var i = 0; i < batchSize; i++)
            probs[i] = outputTensor[i, 1]; // P(fraud=1)

        return probs;
    }

    /// <summary>
    /// Converts P(fraud) (0..1) to Isolation-Forest-style anomaly score
    /// compatible with <see cref="Domain.Entities.AI.AnomalyAlert.SetAnomalyScore"/>.
    /// Mapping: P(fraud) 0.5 → 0.0, P(fraud) 0.75 → -0.5, P(fraud) 1.0 → -1.0.
    /// Lower score = more anomalous, matching IF semantics.
    /// </summary>
    public static float ConvertToAnomalyScore(float fraudProbability) =>
        -2f * (fraudProbability - 0.5f);

    /// <summary>
    /// Generates heuristic explanations from transaction feature values.
    /// </summary>
    public static string GenerateExplanation(
        TransactionFeatures txn, float fraudProbability)
    {
        var reasons = new List<string>();

        if (txn.AmountZScore > 2.0f)
            reasons.Add($"Unusually large transaction amount (₹{txn.Amount:N0})");

        if (txn.IsNight)
            reasons.Add($"Transaction at unusual time ({txn.Hour}:00, nighttime)");

        if (txn.TransactionCount24h > 20)
            reasons.Add($"High transaction frequency ({txn.TransactionCount24h} in 24h)");

        if (txn.Amount % 100m == 0m && txn.Amount > 10_000m)
            reasons.Add($"Large round-number transaction (₹{txn.Amount:N0})");

        return reasons.Count > 0
            ? string.Join("; ", reasons)
            : $"Fraud probability {fraudProbability:F3} exceeds threshold";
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
