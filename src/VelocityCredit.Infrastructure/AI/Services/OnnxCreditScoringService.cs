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
/// ONNX-based credit scoring service.
/// Uses a singleton InferenceSession (thread-safe for concurrent Run() calls).
/// LightGBM binary classifier predicting P(default).
/// </summary>
public sealed class OnnxCreditScoringService : ICreditScoringService, IDisposable
{
    private readonly InferenceSession _session;
    private readonly CreditScoringFeatureMapper _mapper;
    private readonly ILogger<OnnxCreditScoringService> _logger;
    private readonly string _inputName;

    public OnnxCreditScoringService(
        IOptions<AiOptions> aiOptions,
        CreditScoringFeatureMapper mapper,
        ILogger<OnnxCreditScoringService> logger)
    {
        _mapper = mapper;
        _logger = logger;

        var options = aiOptions.Value;
        var modelPath = OnnxModelPathResolver.Resolve(
            options.ModelsPath, options.CreditScoring.ModelFileName);

        var sessionOptions = CreateSessionOptions();
        _session = new InferenceSession(modelPath, sessionOptions);
        _inputName = _session.InputMetadata.Keys.First();

        _logger.LogInformation(
            "Credit scoring ONNX model loaded from {ModelPath}", modelPath);
    }

    /// <inheritdoc />
    public Task<CreditScoreResult> PredictDefaultProbabilityAsync(
        CreditScoringFeatures features,
        CancellationToken cancellationToken = default)
    {
        var featureVector = _mapper.Map(features);

        var tensor = new DenseTensor<float>(
            featureVector, [1, CreditScoringFeatureMapper.FeatureCount]);

        var inputs = new List<NamedOnnxValue>
        {
            NamedOnnxValue.CreateFromTensor(_inputName, tensor)
        };

        using var results = _session.Run(inputs);
        var defaultProbability = ExtractDefaultProbability(results);

        // Build feature importance proxy from input values
        var featureNames = GetFeatureNames();
        var importance = new Dictionary<string, float>();
        for (var i = 0; i < featureVector.Length; i++)
        {
            importance[featureNames[i]] = featureVector[i];
        }

        _logger.LogDebug(
            "Credit score prediction: P(default)={Probability:F4}", defaultProbability);

        return Task.FromResult(new CreditScoreResult(
            (decimal)defaultProbability, importance));
    }

    /// <summary>
    /// Extracts P(default) from LightGBM seq(map(int64,tensor(float))) output.
    /// probabilities[0][1] → P(default=1).
    /// </summary>
    private static float ExtractDefaultProbability(IDisposableReadOnlyCollection<DisposableNamedOnnxValue> results)
    {
        var probResult = results.First(r => r.Name == "probabilities");
        var seqMaps = probResult.AsEnumerable<DisposableNamedOnnxValue>();
        var firstMap = seqMaps.First().AsEnumerable<DisposableNamedOnnxValue>();

        // Navigate the map structure: key=1 (default class)
        foreach (var kv in firstMap)
        {
            if (kv.Name == "1")
                return kv.AsTensor<float>().First();
        }

        // Fallback: if map keys are 0-indexed
        var mapDict = probResult.AsEnumerable<DisposableNamedOnnxValue>()
            .First().AsDictionary<long, float>();
        return mapDict.TryGetValue(1, out var prob) ? prob : 0.5f;
    }

    private static string[] GetFeatureNames() =>
    [
        "log_monthly_income", "employment_stability", "estimated_dti",
        "age_band", "has_existing_emi", "total_delinquencies",
        "has_delinquency", "active_ratio", "unsecured_ratio",
        "credit_mix_count", "log_total_inquiries", "education_encoded",
        "marital_encoded", "gender_encoded"
    ];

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
