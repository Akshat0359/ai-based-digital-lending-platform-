using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using VelocityCredit.Infrastructure.AI.Services;
using VelocityCredit.Infrastructure.Options;

namespace VelocityCredit.Infrastructure.AI.Security;

/// <summary>
/// Thin, thread-safe memoization layer in front of <see cref="ModelIntegrityVerifier"/>.
/// <para>
/// <see cref="ModelIntegrityVerifier.VerifyAllModels"/> computes SHA-256 over every
/// ONNX file — cheap at startup, but expensive when invoked from readiness probes
/// such as <c>/health/ai</c> and <c>/api/v1/ai/status</c>, which may be polled
/// frequently by Kubernetes / Aspire / the Blazor UI.
/// </para>
/// <para>
/// This cache hashes once, then returns the memoised result until any tracked
/// model file changes on disk (LastWriteTimeUtc or Length) — which invalidates
/// the cache and forces a fresh verification on the next call. A short minimum
/// re-check interval also prevents back-to-back <c>stat</c> storms when the
/// endpoint is hammered.
/// </para>
/// <para>
/// Errors are cached as well so a missing/tampered model does not re-throw
/// the expensive path on every probe, but the same stale-detection logic
/// re-runs verification as soon as files change.
/// </para>
/// </summary>
public sealed class ModelIntegrityCache
{
    /// <summary>
    /// Minimum wall-clock interval between <c>stat</c> calls on tracked model
    /// files. Set conservatively so file-system churn from a hot deploy is
    /// noticed within seconds, while routine health-probe polling costs
    /// effectively nothing.
    /// </summary>
    private static readonly TimeSpan MinRecheckInterval = TimeSpan.FromSeconds(30);

    private readonly ModelIntegrityVerifier _verifier;
    private readonly AiOptions _aiOptions;
    private readonly ILogger<ModelIntegrityCache> _logger;
    private readonly TimeProvider _timeProvider;
    private readonly Lock _gate = new();

    private CachedResult? _cached;

    public ModelIntegrityCache(
        ModelIntegrityVerifier verifier,
        IOptions<AiOptions> aiOptions,
        ILogger<ModelIntegrityCache> logger,
        TimeProvider? timeProvider = null)
    {
        _verifier = verifier;
        _aiOptions = aiOptions.Value;
        _logger = logger;
        _timeProvider = timeProvider ?? TimeProvider.System;
    }

    /// <summary>
    /// Returns a memoised verification result. When the tracked files have not
    /// changed since the previous successful call, no hashing occurs; otherwise
    /// re-runs <see cref="ModelIntegrityVerifier.VerifyAllModels"/>.
    /// </summary>
    public VerificationResult GetOrVerify()
    {
        lock (_gate)
        {
            var now = _timeProvider.GetUtcNow();

            // Fast path: within debounce window, return whatever we last saw.
            if (_cached is not null && now - _cached.At < MinRecheckInterval)
                return _cached.Result;

            var signature = BuildSignature();

            // Still-fresh path: files look identical — no rehash needed.
            if (_cached is not null
                && FileSignature.Equal(signature, _cached.Signature))
            {
                _cached = _cached with { At = now };
                return _cached.Result;
            }

            VerificationResult result;
            try
            {
                _verifier.VerifyAllModels();
                result = VerificationResult.Ok();
            }
            catch (Exception ex) when (ex is FileNotFoundException
                                         or InvalidOperationException
                                         or System.Text.Json.JsonException)
            {
                _logger.LogWarning(
                    ex, "ModelIntegrityCache: verification failed; caching failure");
                result = VerificationResult.Fail(ex);
            }

            _cached = new CachedResult(signature, result, now);
            return result;
        }
    }

    /// <summary>
    /// Drops the cached result so the next <see cref="GetOrVerify"/> rehashes.
    /// Useful from warmup / tests.
    /// </summary>
    public void Invalidate()
    {
        lock (_gate)
        {
            _cached = null;
        }
    }

    private FileSignature[] BuildSignature()
    {
        var names = new[]
        {
            _aiOptions.CreditScoring.ModelFileName,
            _aiOptions.FinancialHealth.ModelFileName,
            _aiOptions.AnomalyDetection.ModelFileName,
            _aiOptions.LoanRecommendation.ModelFileName
        };

        var result = new List<FileSignature>(names.Length);
        foreach (var name in names)
        {
            if (string.IsNullOrWhiteSpace(name))
                continue;

            try
            {
                var path = OnnxModelPathResolver.Resolve(_aiOptions.ModelsPath, name);
                var info = new FileInfo(path);
                result.Add(new FileSignature(
                    Path: path,
                    Length: info.Length,
                    LastWriteTimeUtc: info.LastWriteTimeUtc));
            }
            catch (FileNotFoundException)
            {
                // Missing file is itself part of the signature — encode it so
                // an appearing file invalidates the (failure) cache.
                result.Add(new FileSignature(Path: name, Length: -1, LastWriteTimeUtc: DateTime.MinValue));
            }
        }

        return [.. result];
    }

    private readonly record struct FileSignature(string Path, long Length, DateTime LastWriteTimeUtc)
    {
        public static bool Equal(FileSignature[] a, FileSignature[] b)
        {
            if (a.Length != b.Length) return false;
            for (var i = 0; i < a.Length; i++)
            {
                if (!string.Equals(a[i].Path, b[i].Path, StringComparison.Ordinal)
                    || a[i].Length != b[i].Length
                    || a[i].LastWriteTimeUtc != b[i].LastWriteTimeUtc)
                    return false;
            }
            return true;
        }
    }

    private sealed record CachedResult(
        FileSignature[] Signature,
        VerificationResult Result,
        DateTimeOffset At);
}

/// <summary>
/// Memoised outcome of a call to <see cref="ModelIntegrityVerifier.VerifyAllModels"/>.
/// </summary>
public sealed record VerificationResult(bool IsValid, Exception? Error)
{
    public static VerificationResult Ok() => new(true, null);
    public static VerificationResult Fail(Exception error) => new(false, error);
}
