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
/// ONNX-based financial health classification service.
/// Random Forest binary classifier → isotonic calibration (skipped for MVP) → 3-class mapping.
/// Model input: preprocessed float[13] (clipping + derived features applied by mapper).
/// </summary>
public sealed class OnnxFinancialHealthService : IFinancialHealthService, IDisposable
{
    private readonly InferenceSession _session;
    private readonly FinancialHealthFeatureMapper _mapper;
    private readonly FinancialHealthOptions _options;
    private readonly ILogger<OnnxFinancialHealthService> _logger;
    private readonly string _inputName;

    public OnnxFinancialHealthService(
        IOptions<AiOptions> aiOptions,
        FinancialHealthFeatureMapper mapper,
        ILogger<OnnxFinancialHealthService> logger)
    {
        _mapper = mapper;
        _logger = logger;
        _options = aiOptions.Value.FinancialHealth;

        var modelPath = OnnxModelPathResolver.Resolve(
            aiOptions.Value.ModelsPath, _options.ModelFileName);

        var sessionOptions = CreateSessionOptions();
        _session = new InferenceSession(modelPath, sessionOptions);
        _inputName = _session.InputMetadata.Keys.First();

        _logger.LogInformation(
            "Financial health ONNX model loaded from {ModelPath}", modelPath);
    }

    /// <inheritdoc />
    public Task<FinancialHealthResult> ClassifyHealthAsync(
        FinancialHealthFeatures features,
        CancellationToken cancellationToken = default)
    {
        var featureVector = _mapper.Map(features);

        var tensor = new DenseTensor<float>(
            featureVector, [1, FinancialHealthFeatureMapper.FeatureCount]);

        var inputs = new List<NamedOnnxValue>
        {
            NamedOnnxValue.CreateFromTensor(_inputName, tensor)
        };

        using var results = _session.Run(inputs);
        var delinquencyProbability = ExtractDelinquencyProbability(results);

        // Note: Isotonic calibration skipped for MVP; RF probabilities used directly.
        var recommendations = GenerateRecommendations(features, delinquencyProbability);

        _logger.LogDebug(
            "Financial health: P(delinquent)={Probability:F4}",
            delinquencyProbability);

        return Task.FromResult(new FinancialHealthResult(
            delinquencyProbability, recommendations));
    }

    /// <summary>
    /// Extracts P(delinquent) from Random Forest output tensor [1, 2].
    /// Index [0,1] = P(delinquent=1).
    /// </summary>
    private static float ExtractDelinquencyProbability(
        IDisposableReadOnlyCollection<DisposableNamedOnnxValue> results)
    {
        var probResult = results.First(r => r.Name == "probabilities");
        var tensor = probResult.AsTensor<float>();
        return tensor[0, 1]; // P(delinquent=1)
    }

    /// <summary>
    /// Generates actionable recommendations based on feature values and probability.
    /// </summary>
    internal List<string> GenerateRecommendations(
        FinancialHealthFeatures features, float delinquencyProbability)
    {
        var recs = new List<string>();

        if (features.CreditUtilization > 0.6f)
            recs.Add("Reduce credit utilization below 30% to improve your score");

        if (features.DebtToIncomeRatio > 0.4f)
            recs.Add("Your debt-to-income ratio is high; consider debt consolidation");

        if (features.PastDue30_59 > 0 || features.PastDue60_89 > 0 || features.PastDue90Plus > 0)
            recs.Add("Clear overdue payments to improve financial health");

        if (features.MonthlyIncome < 25_000)
            recs.Add("Explore ways to increase income through upskilling or side income");

        if (delinquencyProbability >= _options.AtRiskThreshold)
            recs.Add("Seek financial counseling; your delinquency risk is critical");
        else if (delinquencyProbability >= _options.HealthyThreshold)
            recs.Add("Monitor your finances closely; you are at moderate risk");

        if (recs.Count == 0)
            recs.Add("Your financial health is good! Continue maintaining healthy habits");

        return recs;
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
