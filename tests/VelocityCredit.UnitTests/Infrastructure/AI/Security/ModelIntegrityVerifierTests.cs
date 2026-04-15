using System.Security.Cryptography;
using FluentAssertions;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using VelocityCredit.Infrastructure.AI.Security;
using VelocityCredit.Infrastructure.Options;
using Xunit;

namespace VelocityCredit.UnitTests.Infrastructure.AI.Security;

[Trait("Category", "Unit")]
[Trait("Feature", "AI")]
[Trait("Component", "Security")]
public class ModelIntegrityVerifierTests : IDisposable
{
    private readonly string _tempDir;
    private readonly ModelIntegrityVerifier _sut;

    public ModelIntegrityVerifierTests()
    {
        _tempDir = Path.Combine(Path.GetTempPath(), $"model_verify_{Guid.NewGuid():N}");
        Directory.CreateDirectory(_tempDir);

        var options = Options.Create(new AiOptions { ModelsPath = _tempDir });
        _sut = new ModelIntegrityVerifier(
            options,
            NullLogger<ModelIntegrityVerifier>.Instance);
    }

    // ──────────────────────────────────────────────────────────────────
    //  VerifyModel — correct hash
    // ──────────────────────────────────────────────────────────────────

    [Fact]
    public void VerifyModel_CorrectHash_DoesNotThrow()
    {
        // Arrange
        var (filePath, hash) = CreateTempModelFile("correct_model.onnx", "test-content-abc");

        // Act
        var act = () => _sut.VerifyModel(filePath, hash);

        // Assert
        act.Should().NotThrow();
    }

    // ──────────────────────────────────────────────────────────────────
    //  VerifyModel — incorrect hash
    // ──────────────────────────────────────────────────────────────────

    [Fact]
    public void VerifyModel_IncorrectHash_ThrowsInvalidOperationException()
    {
        // Arrange
        var (filePath, _) = CreateTempModelFile("bad_model.onnx", "real-content");
        const string wrongHash = "0000000000000000000000000000000000000000000000000000000000000000";

        // Act
        var act = () => _sut.VerifyModel(filePath, wrongHash);

        // Assert
        act.Should().Throw<InvalidOperationException>()
            .WithMessage("*integrity verification FAILED*")
            .WithMessage("*tampered*");
    }

    // ──────────────────────────────────────────────────────────────────
    //  VerifyModel — case-insensitive hash comparison
    // ──────────────────────────────────────────────────────────────────

    [Fact]
    public void VerifyModel_CaseInsensitiveHash_DoesNotThrow()
    {
        // Arrange
        var (filePath, lowerHash) = CreateTempModelFile("case_model.onnx", "case-test-data");
        var upperHash = lowerHash.ToUpperInvariant();
        var mixedHash = new string(lowerHash.Select(
            (c, i) => i % 2 == 0 ? char.ToUpper(c) : char.ToLower(c)).ToArray());

        // Act & Assert — all three casings should pass
        var actLower = () => _sut.VerifyModel(filePath, lowerHash);
        var actUpper = () => _sut.VerifyModel(filePath, upperHash);
        var actMixed = () => _sut.VerifyModel(filePath, mixedHash);

        actLower.Should().NotThrow();
        actUpper.Should().NotThrow();
        actMixed.Should().NotThrow();
    }

    // ──────────────────────────────────────────────────────────────────
    //  VerifyModel — missing file
    // ──────────────────────────────────────────────────────────────────

    [Fact]
    public void VerifyModel_MissingFile_ThrowsFileNotFoundException()
    {
        // Arrange
        var missingPath = Path.Combine(_tempDir, "nonexistent.onnx");

        // Act
        var act = () => _sut.VerifyModel(missingPath, "abc123");

        // Assert
        act.Should().Throw<FileNotFoundException>();
    }

    // ──────────────────────────────────────────────────────────────────
    //  VerifyAllModels — with real model files (conditional)
    // ──────────────────────────────────────────────────────────────────

    [Fact(Skip = "Requires model_registry.json and ONNX files in the test output directory")]
    public void VerifyAllModels_WithRealModels_VerifiesSuccessfully()
    {
        // This test would need the actual AI/Models directory with
        // model_registry.json and all 4 ONNX files to be present.
        // It is skipped by default because the model files are large
        // binaries typically not included in test output.
        var realOptions = Options.Create(new AiOptions());
        var verifier = new ModelIntegrityVerifier(
            realOptions,
            NullLogger<ModelIntegrityVerifier>.Instance);

        var act = () => verifier.VerifyAllModels();

        act.Should().NotThrow();
    }

    // ──────────────────────────────────────────────────────────────────
    //  VerifyModel — empty file produces valid hash
    // ──────────────────────────────────────────────────────────────────

    [Fact]
    public void VerifyModel_EmptyFile_MatchesEmptyFileHash()
    {
        // Arrange — SHA-256 of empty input is a well-known constant
        var (filePath, hash) = CreateTempModelFile("empty.onnx", string.Empty);

        // Act
        var act = () => _sut.VerifyModel(filePath, hash);

        // Assert
        act.Should().NotThrow();
    }

    // ──────────────────────────────────────────────────────────────────
    //  VerifyAllModels — config/registry mismatch
    // ──────────────────────────────────────────────────────────────────

    [Fact]
    public void VerifyAllModels_ThrowsWhenConfiguredModelNotInRegistry()
    {
        // Arrange — create registry with only one model, but config references a different file
        var registryDir = Path.Combine(Path.GetTempPath(), $"reg_mismatch_{Guid.NewGuid():N}");
        Directory.CreateDirectory(registryDir);

        try
        {
            var (_, hash) = CreateTempModelFileIn(registryDir, "model_a.onnx", "content-a");
            var registryJson = System.Text.Json.JsonSerializer.Serialize(new
            {
                models = new[] { new { id = "model_a", fileName = "model_a.onnx", sha256 = hash } }
            });
            File.WriteAllText(Path.Combine(registryDir, "model_registry.json"), registryJson);

            // Config references "custom_model.onnx" which is NOT in the registry
            var options = Options.Create(new AiOptions
            {
                ModelsPath = registryDir,
                CreditScoring = new CreditScoringOptions { ModelFileName = "custom_model.onnx" }
            });
            var verifier = new ModelIntegrityVerifier(
                options, NullLogger<ModelIntegrityVerifier>.Instance);

            // Act
            var act = () => verifier.VerifyAllModels();

            // Assert
            act.Should().Throw<InvalidOperationException>()
                .WithMessage("*custom_model.onnx*")
                .WithMessage("*no matching entry*");
        }
        finally
        {
            Directory.Delete(registryDir, recursive: true);
        }
    }

    [Fact]
    public void VerifyAllModels_SucceedsWhenAllConfiguredModelsAreInRegistry()
    {
        // Arrange — create registry with all 4 default model files
        var registryDir = Path.Combine(Path.GetTempPath(), $"reg_match_{Guid.NewGuid():N}");
        Directory.CreateDirectory(registryDir);

        try
        {
            var defaultOptions = new AiOptions();
            string[] fileNames =
            [
                defaultOptions.CreditScoring.ModelFileName,
                defaultOptions.FinancialHealth.ModelFileName,
                defaultOptions.AnomalyDetection.ModelFileName,
                defaultOptions.LoanRecommendation.ModelFileName
            ];

            var models = new List<object>();
            foreach (var fn in fileNames)
            {
                var (_, hash) = CreateTempModelFileIn(registryDir, fn, $"content-{fn}");
                models.Add(new { id = fn, fileName = fn, sha256 = hash });
            }

            var registryJson = System.Text.Json.JsonSerializer.Serialize(new { models });
            File.WriteAllText(Path.Combine(registryDir, "model_registry.json"), registryJson);

            var options = Options.Create(new AiOptions { ModelsPath = registryDir });
            var verifier = new ModelIntegrityVerifier(
                options, NullLogger<ModelIntegrityVerifier>.Instance);

            // Act
            var act = () => verifier.VerifyAllModels();

            // Assert
            act.Should().NotThrow();
        }
        finally
        {
            Directory.Delete(registryDir, recursive: true);
        }
    }

    // ──────────────────────────────────────────────────────────────────
    //  Helpers
    // ──────────────────────────────────────────────────────────────────

    /// <summary>
    /// Creates a temporary file with the given content and returns its path
    /// together with the lowercase hex SHA-256 hash.
    /// </summary>
    private (string FilePath, string Sha256Hash) CreateTempModelFile(
        string fileName, string content)
    {
        return CreateTempModelFileIn(_tempDir, fileName, content);
    }

    private static (string FilePath, string Sha256Hash) CreateTempModelFileIn(
        string directory, string fileName, string content)
    {
        var filePath = Path.Combine(directory, fileName);
        File.WriteAllText(filePath, content);

        using var stream = File.OpenRead(filePath);
        var hashBytes = SHA256.HashData(stream);
        var hash = Convert.ToHexStringLower(hashBytes);

        return (filePath, hash);
    }

    public void Dispose()
    {
        try
        {
            if (Directory.Exists(_tempDir))
                Directory.Delete(_tempDir, recursive: true);
        }
        catch
        {
            // Best-effort cleanup; CI runners will reclaim disk.
        }
    }
}
