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
    /// A single aggregated warning is logged when any values are sanitized.
    /// </summary>
    /// <param name="features">Raw feature vector (not modified).</param>
    /// <param name="modelName">Model name used in log messages.</param>
    /// <returns>A new array with sanitized values.</returns>
    public float[] SanitizeInput(float[] features, string modelName)
    {
        var sanitized = new float[features.Length];
        var sanitizedIndices = new List<int>();

        for (var i = 0; i < features.Length; i++)
        {
            var value = features[i];

            if (float.IsNaN(value))
            {
                sanitized[i] = 0f;
                sanitizedIndices.Add(i);
            }
            else if (float.IsPositiveInfinity(value))
            {
                sanitized[i] = float.MaxValue;
                sanitizedIndices.Add(i);
            }
            else if (float.IsNegativeInfinity(value))
            {
                sanitized[i] = float.MinValue;
                sanitizedIndices.Add(i);
            }
            else
            {
                sanitized[i] = value;
            }
        }

        if (sanitizedIndices.Count > 0)
        {
            var displayIndices = sanitizedIndices.Count <= 10
                ? string.Join(", ", sanitizedIndices)
                : $"{string.Join(", ", sanitizedIndices.Take(10))} ...and {sanitizedIndices.Count - 10} more";

            _logger.LogWarning(
                "Model {ModelName}: sanitized {Count} feature(s) at indices [{Indices}]",
                modelName,
                sanitizedIndices.Count,
                displayIndices);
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
