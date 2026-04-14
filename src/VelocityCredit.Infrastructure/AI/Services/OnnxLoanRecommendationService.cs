using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Microsoft.ML.OnnxRuntime;
using Microsoft.ML.OnnxRuntime.Tensors;
using VelocityCredit.Application.Abstractions.AI;
using VelocityCredit.Infrastructure.AI.Mappers;
using VelocityCredit.Infrastructure.Options;

namespace VelocityCredit.Infrastructure.AI.Services;

/// <summary>
/// ONNX-based loan recommendation service.
/// XGBoost multi-class classifier: 4 product types (Personal, Business, Education, Emergency).
/// </summary>
public sealed class OnnxLoanRecommendationService : ILoanRecommendationService, IDisposable
{
    private readonly InferenceSession _session;
    private readonly LoanRecommendationFeatureMapper _mapper;
    private readonly LoanRecommendationOptions _options;
    private readonly ILogger<OnnxLoanRecommendationService> _logger;
    private readonly string _inputName;

    private static readonly string[] ProductNames =
        ["Personal", "Business", "Education", "Emergency"];

    public OnnxLoanRecommendationService(
        IOptions<AiOptions> aiOptions,
        LoanRecommendationFeatureMapper mapper,
        ILogger<OnnxLoanRecommendationService> logger)
    {
        _mapper = mapper;
        _logger = logger;
        _options = aiOptions.Value.LoanRecommendation;

        var modelPath = OnnxModelPathResolver.Resolve(
            aiOptions.Value.ModelsPath, _options.ModelFileName);

        var sessionOptions = CreateSessionOptions();
        _session = new InferenceSession(modelPath, sessionOptions);
        _inputName = _session.InputMetadata.Keys.First();

        _logger.LogInformation(
            "Loan recommendation ONNX model loaded from {ModelPath}", modelPath);
    }

    /// <inheritdoc />
    public Task<LoanRecommendationResult> RecommendAsync(
        LoanRecommendationFeatures features,
        CancellationToken cancellationToken = default)
    {
        var featureVector = _mapper.Map(features);

        var tensor = new DenseTensor<float>(
            featureVector, [1, LoanRecommendationFeatureMapper.FeatureCount]);

        var inputs = new List<NamedOnnxValue>
        {
            NamedOnnxValue.CreateFromTensor(_inputName, tensor)
        };

        using var results = _session.Run(inputs);
        var probabilities = ExtractProbabilities(results);

        var recommendations = new List<ProductRecommendation>();
        for (var i = 0; i < probabilities.Length; i++)
        {
            if (probabilities[i] >= _options.MinProbabilityThreshold)
            {
                recommendations.Add(new ProductRecommendation(
                    i, probabilities[i], ProductNames[i]));
            }
        }

        // Sort by probability descending
        recommendations.Sort((a, b) => b.Probability.CompareTo(a.Probability));

        _logger.LogDebug(
            "Loan recommendation: {Count} products above threshold",
            recommendations.Count);

        return Task.FromResult(new LoanRecommendationResult(recommendations));
    }

    /// <summary>
    /// Extracts per-class probabilities from XGBoost output tensor [1, 4].
    /// </summary>
    private static float[] ExtractProbabilities(
        IDisposableReadOnlyCollection<DisposableNamedOnnxValue> results)
    {
        var probResult = results.First(r => r.Name == "probabilities");
        var tensor = probResult.AsTensor<float>();
        var probs = new float[4];

        for (var i = 0; i < 4; i++)
            probs[i] = tensor[0, i];

        return probs;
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
