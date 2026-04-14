using Microsoft.Extensions.Logging;

namespace VelocityCredit.Infrastructure.AI.Services;

/// <summary>
/// Sanitizes ONNX feature vectors before inference and validates model outputs.
/// <para>
/// Pre-inference (Section 22.2): replaces NaN → 0f, ±Infinity → clamped float bounds.
/// Post-inference (Section 26.2): rejects NaN / Infinity outputs as errors.
/// </para>
/// Registered as Singleton (stateless).
/// </summary>
public sealed class FeatureVectorSanitizer
{
    private readonly ILogger<FeatureVectorSanitizer> _logger;

    public FeatureVectorSanitizer(ILogger<FeatureVectorSanitizer> logger)
    {
        _logger = logger;
    }

    /// <summary>
    /// Returns a sanitized copy of <paramref name="features"/>.
    /// The original array is never modified.
    /// <list type="bullet">
    ///   <item><description>NaN → 0f</description></item>
    ///   <item><description>+Infinity → <see cref="float.MaxValue"/></description></item>
    ///   <item><description>-Infinity → <see cref="float.MinValue"/></description></item>
    /// </list>
    /// </summary>
    /// <param name="features">Raw feature vector (not modified).</param>
    /// <param name="modelName">Model name used in log messages.</param>
    /// <returns>A new array with sanitized values.</returns>
    public float[] SanitizeInput(float[] features, string modelName)
    {
        var sanitized = new float[features.Length];

        for (var i = 0; i < features.Length; i++)
        {
            var value = features[i];

            if (float.IsNaN(value))
            {
                _logger.LogWarning(
                    "Model {ModelName}: feature[{Index}] was NaN, replaced with 0",
                    modelName, i);
                sanitized[i] = 0f;
            }
            else if (float.IsPositiveInfinity(value))
            {
                _logger.LogWarning(
                    "Model {ModelName}: feature[{Index}] was +Infinity, clamped to float.MaxValue",
                    modelName, i);
                sanitized[i] = float.MaxValue;
            }
            else if (float.IsNegativeInfinity(value))
            {
                _logger.LogWarning(
                    "Model {ModelName}: feature[{Index}] was -Infinity, clamped to float.MinValue",
                    modelName, i);
                sanitized[i] = float.MinValue;
            }
            else
            {
                sanitized[i] = value;
            }
        }

        return sanitized;
    }

    /// <summary>
    /// Validates that an ONNX model output is a finite number.
    /// Returns <c>false</c> and logs an error when the value is NaN or Infinity.
    /// </summary>
    /// <param name="value">The scalar output from the model.</param>
    /// <param name="modelName">Model name used in log messages.</param>
    /// <returns><c>true</c> if valid; <c>false</c> otherwise.</returns>
    public bool IsValidOutput(float value, string modelName)
    {
        if (float.IsFinite(value))
        {
            return true;
        }

        _logger.LogError(
            "Model {ModelName}: inference produced invalid output {Value}",
            modelName, value);

        return false;
    }
}
