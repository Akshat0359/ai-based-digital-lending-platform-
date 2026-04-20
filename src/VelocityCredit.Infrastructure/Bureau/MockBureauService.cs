using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using VelocityCredit.Domain.Abstractions;
using VelocityCredit.Domain.Enums;
using VelocityCredit.Infrastructure.Options;

namespace VelocityCredit.Infrastructure.Bureau;

/// <summary>
/// Deterministic in-memory <see cref="IBureauService"/> used for demos,
/// local development, and tests. Returns a reproducible score derived from
/// the borrower's PAN — the same PAN always maps to the same score, across
/// process restarts and across test runs.
/// </summary>
/// <remarks>
/// <para>
/// The score is emphatically NOT derived from the borrower's uploaded bank
/// transactions. The upload flow merely orchestrates a bureau call; the
/// score itself is produced by a standalone, swappable provider (real or
/// mock). Keeping this invariant protects the ONNX credit-scoring model
/// from circular features and silent bias.
/// </para>
/// <para>
/// Score distribution: mapped into a clipped Gaussian centred around 720
/// with a standard deviation of 80, clamped to [300, 900]. This matches
/// the rough shape of real Indian CIBIL distributions and yields a plausible
/// mix of scores across a demo user base without ever producing an
/// out-of-band value.
/// </para>
/// <para>
/// No PAN is written to logs — only the first-2 and last-2 characters.
/// </para>
/// </remarks>
public sealed class MockBureauService : IBureauService
{
    // Anchor constants for the clipped-Gaussian distribution.
    private const double TargetMean = 720.0;
    private const double TargetStdDev = 80.0;
    private const int ScoreFloor = 300;
    private const int ScoreCeiling = 900;

    private readonly IOptionsMonitor<BureauOptions> _options;
    private readonly TimeProvider _clock;
    private readonly ILogger<MockBureauService> _logger;

    public MockBureauService(
        IOptionsMonitor<BureauOptions> options,
        TimeProvider clock,
        ILogger<MockBureauService> logger)
    {
        _options = options;
        _clock = clock;
        _logger = logger;
    }

    public async Task<BureauCheckResult> FetchScoreAsync(
        BureauCheckRequest request,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);

        if (string.IsNullOrWhiteSpace(request.PanNumber))
        {
            throw new BureauCheckException(
                BureauCheckFailureReason.ProviderContractError,
                "PAN number is required for a bureau lookup.");
        }

        var opts = _options.CurrentValue;
        var normalisedPan = NormalisePan(request.PanNumber);
        var maskedPan = MaskPan(normalisedPan);

        // Simulated latency — capped and bounded to keep tests fast but
        // still exercise true-async code paths.
        var maxLatency = Math.Clamp(opts.MockMaxLatencyMs, 0, 5_000);
        if (maxLatency > 0)
        {
            var jitter = (int)(DeriveUnit(normalisedPan, salt: "latency") * maxLatency);
            if (jitter > 0)
                await Task.Delay(jitter, cancellationToken).ConfigureAwait(false);
        }

        // Simulated failure injection (for negative-path tests).
        var failureRate = Math.Clamp(opts.SimulatedFailureRate, 0.0, 1.0);
        if (failureRate > 0.0)
        {
            var failureDraw = DeriveUnit(normalisedPan, salt: "failure");
            if (failureDraw < failureRate)
            {
                _logger.LogWarning(
                    "Mock bureau: simulated failure for PAN {MaskedPan} (rate={Rate:F2}, draw={Draw:F3})",
                    maskedPan, failureRate, failureDraw);

                throw new BureauCheckException(
                    BureauCheckFailureReason.SimulatedFailure,
                    $"Mock bureau simulated a failure (configured rate {failureRate:P0}).");
            }
        }

        var score = ComputeScore(normalisedPan);
        var validity = TimeSpan.FromDays(Math.Max(1, opts.CacheValidityDays));
        var checkedAt = _clock.GetUtcNow().UtcDateTime;
        var providerRef = $"MOCK-{Guid.NewGuid():N}";

        var rawPayload = JsonSerializer.Serialize(new
        {
            provider = "Mock",
            score,
            borrowerId = request.BorrowerId,
            panMasked = maskedPan,
            checkedAtUtc = checkedAt.ToString("O", CultureInfo.InvariantCulture),
            providerReference = providerRef,
            validityDays = validity.TotalDays,
        });

        _logger.LogInformation(
            "Mock bureau: PAN {MaskedPan} → Score {Score} (ref {ProviderReference}, validity {ValidityDays}d)",
            maskedPan, score, providerRef, validity.TotalDays);

        return new BureauCheckResult
        {
            Score = score,
            Source = BureauScoreSource.Mock,
            ProviderReference = providerRef,
            CheckedAtUtc = checkedAt,
            Validity = validity,
            RawResponseJson = rawPayload,
        };
    }

    /// <summary>
    /// Computes a deterministic score in [300, 900] for the given PAN by
    /// sampling a clipped Gaussian anchored at <see cref="TargetMean"/>.
    /// Exposed as <c>internal</c> for unit tests.
    /// </summary>
    internal static int ComputeScore(string normalisedPan)
    {
        // Box–Muller transform from two uniform draws derived from PAN bytes.
        var u1 = Math.Max(DeriveUnit(normalisedPan, salt: "score-u1"), 1e-9);
        var u2 = DeriveUnit(normalisedPan, salt: "score-u2");

        var z = Math.Sqrt(-2.0 * Math.Log(u1)) * Math.Cos(2.0 * Math.PI * u2);
        var raw = TargetMean + (z * TargetStdDev);
        var clamped = Math.Clamp(raw, ScoreFloor, ScoreCeiling);
        return (int)Math.Round(clamped, MidpointRounding.AwayFromZero);
    }

    /// <summary>
    /// Hashes PAN+salt with SHA-256 and maps the first 8 bytes to a value
    /// in [0, 1). Stable across architectures and runtimes.
    /// </summary>
    internal static double DeriveUnit(string normalisedPan, string salt)
    {
        var material = Encoding.UTF8.GetBytes($"{normalisedPan}|{salt}");
        Span<byte> hash = stackalloc byte[32];
        SHA256.HashData(material, hash);

        ulong packed = 0UL;
        for (var i = 0; i < 8; i++)
            packed = (packed << 8) | hash[i];

        // Drop top bit so the division stays <1.0 even on boundary hashes.
        var unit = (packed & 0x7FFF_FFFF_FFFF_FFFFUL) / (double)long.MaxValue;
        return Math.Min(unit, 0.9999999999);
    }

    internal static string NormalisePan(string pan) =>
        (pan ?? string.Empty).Trim().ToUpperInvariant();

    /// <summary>
    /// Produces a log-safe rendering of a PAN that keeps only the first-2
    /// and last-2 characters. PAN is PII and must never appear verbatim in
    /// logs or telemetry.
    /// </summary>
    internal static string MaskPan(string pan)
    {
        if (string.IsNullOrEmpty(pan))
            return "****";

        if (pan.Length <= 4)
            return new string('*', pan.Length);

        var head = pan[..2];
        var tail = pan[^2..];
        return $"{head}{new string('*', pan.Length - 4)}{tail}";
    }
}
