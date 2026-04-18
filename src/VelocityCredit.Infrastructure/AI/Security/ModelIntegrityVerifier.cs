using System.Security.Cryptography;
using System.Text.Json;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using VelocityCredit.Infrastructure.AI.Services;
using VelocityCredit.Infrastructure.Options;

namespace VelocityCredit.Infrastructure.AI.Security;

/// <summary>
/// Verifies ONNX model file integrity at startup by computing SHA-256 hashes
/// and comparing against expected values stored in model_registry.json.
/// Also cross-checks that every model filename referenced in <see cref="AiOptions"/>
/// has a corresponding registry entry, so config overrides cannot bypass verification.
/// Fails fast on mismatch to prevent tampered or corrupted models from loading.
/// </summary>
public class ModelIntegrityVerifier
{
    private const string RegistryFileName = "model_registry.json";

    private readonly AiOptions _aiOptions;
    private readonly ILogger<ModelIntegrityVerifier> _logger;

    public ModelIntegrityVerifier(
        IOptions<AiOptions> aiOptions,
        ILogger<ModelIntegrityVerifier> logger)
    {
        _aiOptions = aiOptions.Value;
        _logger = logger;
    }

    /// <summary>
    /// Verifies all models listed in model_registry.json and ensures every model
    /// filename configured in <see cref="AiOptions"/> has a matching registry entry.
    /// </summary>
    /// <exception cref="InvalidOperationException">
    /// Thrown when the registry contains invalid entries, a hash mismatch is detected,
    /// or a configured model filename has no corresponding registry entry.
    /// </exception>
    /// <exception cref="FileNotFoundException">
    /// Thrown when the model registry file or a referenced model file cannot be found.
    /// </exception>
    /// <exception cref="JsonException">
    /// Thrown when the model registry file contains malformed JSON.
    /// </exception>
    public virtual void VerifyAllModels()
    {
        _logger.LogInformation("Starting model integrity verification");

        var registry = LoadRegistry();
        var registryByFileName = registry.Models
            .Where(e => !string.IsNullOrWhiteSpace(e.FileName))
            .ToDictionary(e => e.FileName, StringComparer.OrdinalIgnoreCase);

        // Ensure every configured model filename is present in the registry
        ValidateConfiguredModelsInRegistry(registryByFileName);

        var verifiedCount = 0;

        foreach (var entry in registry.Models)
        {
            if (string.IsNullOrWhiteSpace(entry.FileName) ||
                string.IsNullOrWhiteSpace(entry.Sha256))
            {
                throw new InvalidOperationException(
                    $"Model registry entry '{entry.Id}' is missing fileName or sha256.");
            }

            var modelPath = OnnxModelPathResolver.Resolve(_aiOptions.ModelsPath, entry.FileName);
            VerifyModel(modelPath, entry.Sha256);
            verifiedCount++;
        }

        _logger.LogInformation(
            "Model integrity verification completed successfully for {Count} model(s)",
            verifiedCount);
    }

    /// <summary>
    /// Verifies a single model file against its expected SHA-256 hash.
    /// </summary>
    /// <param name="modelPath">Absolute path to the ONNX model file.</param>
    /// <param name="expectedHash">Expected lowercase hex-encoded SHA-256 hash.</param>
    /// <exception cref="InvalidOperationException">
    /// Thrown when the computed hash does not match the expected hash.
    /// </exception>
    public void VerifyModel(string modelPath, string expectedHash)
    {
        var actualHash = ComputeSha256(modelPath);
        var expected = expectedHash.ToUpperInvariant();
        var actual = actualHash.ToUpperInvariant();

        if (string.Equals(expected, actual, StringComparison.Ordinal))
        {
            _logger.LogInformation(
                "Model integrity verified: {ModelFile} (SHA-256: {Hash})",
                Path.GetFileName(modelPath),
                actualHash);
            return;
        }

        var message =
            $"Model integrity verification FAILED for '{Path.GetFileName(modelPath)}'. " +
            $"Expected SHA-256: {expectedHash}, Actual: {actualHash}. " +
            "The model file may be tampered with or corrupted.";

        _logger.LogCritical("{Message}", message);
        throw new InvalidOperationException(message);
    }

    private ModelRegistry LoadRegistry()
    {
        var registryPath = ResolveRegistryPath();

        _logger.LogDebug("Loading model registry from {Path}", registryPath);

        using var stream = File.OpenRead(registryPath);
        var registry = JsonSerializer.Deserialize<ModelRegistry>(stream);

        if (registry?.Models is null or { Count: 0 })
        {
            throw new InvalidOperationException(
                $"Model registry at '{registryPath}' contains no model entries.");
        }

        return registry;
    }

    /// <summary>
    /// Validates that every model filename in <see cref="AiOptions"/> has a matching
    /// entry in the model registry. Prevents config overrides from loading unverified models.
    /// </summary>
    private void ValidateConfiguredModelsInRegistry(
        Dictionary<string, ModelRegistryEntry> registryByFileName)
    {
        var configuredFileNames = new[]
        {
            _aiOptions.CreditScoring.ModelFileName,
            _aiOptions.FinancialHealth.ModelFileName,
            _aiOptions.AnomalyDetection.ModelFileName,
            _aiOptions.LoanRecommendation.ModelFileName
        };

        foreach (var fileName in configuredFileNames)
        {
            if (string.IsNullOrWhiteSpace(fileName))
                continue;

            if (!registryByFileName.ContainsKey(fileName))
            {
                throw new InvalidOperationException(
                    $"Configured model file '{fileName}' has no matching entry in model_registry.json. " +
                    "All model files loaded at runtime must be listed in the registry with a valid SHA-256 hash.");
            }
        }
    }

    private string ResolveRegistryPath()
    {
        // Follow the same resolution strategy as OnnxModelPathResolver:
        // 1. AppContext.BaseDirectory (deployed / published)
        // 2. Current working directory (development)
        var primary = Path.Combine(AppContext.BaseDirectory, _aiOptions.ModelsPath, RegistryFileName);
        if (File.Exists(primary))
            return primary;

        var fallback = Path.Combine(Directory.GetCurrentDirectory(), _aiOptions.ModelsPath, RegistryFileName);
        if (File.Exists(fallback))
            return fallback;

        throw new FileNotFoundException(
            $"Model registry file '{RegistryFileName}' not found. " +
            $"Searched: '{primary}' and '{fallback}'. " +
            "Ensure model_registry.json is copied to the output directory.");
    }

    private static string ComputeSha256(string filePath)
    {
        using var stream = File.OpenRead(filePath);
        var hashBytes = SHA256.HashData(stream);
        return Convert.ToHexStringLower(hashBytes);
    }
}
