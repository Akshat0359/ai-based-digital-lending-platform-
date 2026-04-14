namespace VelocityCredit.Infrastructure.AI.Services;

/// <summary>
/// Resolves ONNX model file paths from the configured models directory.
/// Checks AppContext.BaseDirectory first (deployed), then Directory.GetCurrentDirectory() (dev).
/// </summary>
internal static class OnnxModelPathResolver
{
    /// <summary>
    /// Resolves the full path to an ONNX model file.
    /// </summary>
    /// <param name="modelsPath">Relative models directory (e.g., "AI/Models").</param>
    /// <param name="modelFileName">Model file name (e.g., "credit_scoring_v1.onnx").</param>
    /// <returns>The full file path.</returns>
    /// <exception cref="FileNotFoundException">Thrown when the model file cannot be found.</exception>
    public static string Resolve(string modelsPath, string modelFileName)
    {
        // Primary: AppContext.BaseDirectory (deployed / published)
        var primary = Path.Combine(AppContext.BaseDirectory, modelsPath, modelFileName);
        if (File.Exists(primary))
            return primary;

        // Fallback: current directory (development)
        var fallback = Path.Combine(Directory.GetCurrentDirectory(), modelsPath, modelFileName);
        if (File.Exists(fallback))
            return fallback;

        throw new FileNotFoundException(
            $"ONNX model file '{modelFileName}' not found. " +
            $"Searched: '{primary}' and '{fallback}'. " +
            "Ensure the model file is copied to the output directory.");
    }
}
