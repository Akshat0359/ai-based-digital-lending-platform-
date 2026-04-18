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
public sealed class ModelIntegrityCacheTests : IDisposable
{
    private readonly List<string> _tempDirs = new();

    [Fact]
    public void GetOrVerify_RepeatCallsWithUnchangedFiles_VerifiesOnce()
    {
        var dir = CreateRegistryWithAllModels();
        var options = Options.Create(new AiOptions { ModelsPath = dir });
        var probe = new CountingVerifier(options);
        var cache = new ModelIntegrityCache(probe, options, NullLogger<ModelIntegrityCache>.Instance);

        // Call many times
        for (var i = 0; i < 10; i++)
        {
            var result = cache.GetOrVerify();
            result.IsValid.Should().BeTrue();
        }

        probe.CallCount.Should().Be(1, because: "identical files on disk must not trigger rehashing");
    }

    [Fact]
    public void GetOrVerify_FileContentChanges_RevalidatesOnNextCall()
    {
        var dir = CreateRegistryWithAllModels();
        var options = Options.Create(new AiOptions { ModelsPath = dir });
        var probe = new CountingVerifier(options);
        var fakeTime = new FakeTimeProvider();
        var cache = new ModelIntegrityCache(probe, options, NullLogger<ModelIntegrityCache>.Instance, fakeTime);

        cache.GetOrVerify().IsValid.Should().BeTrue();

        // Change a file's content so its length/mtime changes — registry hash now mismatches.
        var target = Path.Combine(dir, new AiOptions().CreditScoring.ModelFileName);
        File.WriteAllText(target, "tampered-content-longer");
        // Advance past the debounce window so the cache is allowed to look again.
        fakeTime.Advance(TimeSpan.FromMinutes(5));

        var result = cache.GetOrVerify();
        result.IsValid.Should().BeFalse(
            because: "content changes must invalidate the cache and surface a fresh failure");
        probe.CallCount.Should().Be(2);
    }

    [Fact]
    public void GetOrVerify_WithinDebounceWindow_DoesNotStatFiles()
    {
        var dir = CreateRegistryWithAllModels();
        var options = Options.Create(new AiOptions { ModelsPath = dir });
        var probe = new CountingVerifier(options);
        var fakeTime = new FakeTimeProvider();
        var cache = new ModelIntegrityCache(probe, options, NullLogger<ModelIntegrityCache>.Instance, fakeTime);

        cache.GetOrVerify().IsValid.Should().BeTrue();

        // Tamper with the file within the debounce window — cache should still
        // return the stale "ok" result until the debounce window elapses.
        var target = Path.Combine(dir, new AiOptions().CreditScoring.ModelFileName);
        File.WriteAllText(target, "tampered-but-still-within-debounce");
        fakeTime.Advance(TimeSpan.FromSeconds(5));

        cache.GetOrVerify().IsValid.Should().BeTrue(
            because: "within the short debounce window we trust the last-known state to avoid stat storms");
        probe.CallCount.Should().Be(1);
    }

    [Fact]
    public void GetOrVerify_FailureResultIsAlsoCached()
    {
        var emptyDir = Path.Combine(Path.GetTempPath(), $"ai_mic_{Guid.NewGuid():N}");
        Directory.CreateDirectory(emptyDir);
        _tempDirs.Add(emptyDir);
        var options = Options.Create(new AiOptions { ModelsPath = emptyDir });
        var probe = new CountingVerifier(options);
        var cache = new ModelIntegrityCache(probe, options, NullLogger<ModelIntegrityCache>.Instance);

        cache.GetOrVerify().IsValid.Should().BeFalse();
        cache.GetOrVerify().IsValid.Should().BeFalse();
        cache.GetOrVerify().IsValid.Should().BeFalse();

        probe.CallCount.Should().Be(1,
            because: "a failing probe is also cached — we shouldn't hammer the disk when models are missing");
    }

    // ── Helpers ───────────────────────────────────────────────────────────

    private string CreateRegistryWithAllModels()
    {
        var dir = Path.Combine(Path.GetTempPath(), $"ai_mic_{Guid.NewGuid():N}");
        Directory.CreateDirectory(dir);
        _tempDirs.Add(dir);

        var defaults = new AiOptions();
        string[] files =
        [
            defaults.CreditScoring.ModelFileName,
            defaults.FinancialHealth.ModelFileName,
            defaults.AnomalyDetection.ModelFileName,
            defaults.LoanRecommendation.ModelFileName
        ];

        var models = new List<object>();
        foreach (var fn in files)
        {
            var path = Path.Combine(dir, fn);
            File.WriteAllText(path, $"content-{fn}");
            using var stream = File.OpenRead(path);
            var hash = Convert.ToHexStringLower(SHA256.HashData(stream));
            models.Add(new { id = fn, fileName = fn, sha256 = hash });
        }

        var json = System.Text.Json.JsonSerializer.Serialize(new { models });
        File.WriteAllText(Path.Combine(dir, "model_registry.json"), json);
        return dir;
    }

    private sealed class CountingVerifier : ModelIntegrityVerifier
    {
        public int CallCount { get; private set; }

        public CountingVerifier(IOptions<AiOptions> options)
            : base(options, NullLogger<ModelIntegrityVerifier>.Instance) { }

        public override void VerifyAllModels()
        {
            CallCount++;
            base.VerifyAllModels();
        }
    }

    private sealed class FakeTimeProvider : TimeProvider
    {
        private DateTimeOffset _now = DateTimeOffset.UtcNow;
        public override DateTimeOffset GetUtcNow() => _now;
        public void Advance(TimeSpan by) => _now = _now.Add(by);
    }

    public void Dispose()
    {
        foreach (var dir in _tempDirs)
        {
            try { Directory.Delete(dir, recursive: true); } catch { /* best effort */ }
        }
    }
}
