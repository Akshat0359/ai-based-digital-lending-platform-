namespace VelocityCredit.Infrastructure.Options;

/// <summary>
/// Binding target for the <c>Bureau</c> configuration section. Controls
/// which <c>IBureauService</c> implementation is registered and the
/// behavioural knobs of the mock provider.
/// </summary>
public class BureauOptions
{
    public const string SectionName = "Bureau";

    /// <summary>
    /// Provider selector. Supported today: "Mock". Values like "Cibil" or
    /// "Experian" are reserved for real-provider implementations and fall
    /// back to Mock until wired.
    /// </summary>
    public string Provider { get; set; } = "Mock";

    /// <summary>How long a freshly-fetched score is considered valid. Default: 90 days (industry standard).</summary>
    public int CacheValidityDays { get; set; } = 90;

    /// <summary>
    /// Probability in [0.0, 1.0] that the mock service throws a simulated
    /// <c>SimulatedFailure</c> error. Non-zero values only belong in
    /// non-production environments used for negative-path testing.
    /// Ignored by real providers.
    /// </summary>
    public double SimulatedFailureRate { get; set; } = 0.0;

    /// <summary>
    /// Upper bound on the artificial delay the mock adds before returning.
    /// Keeps tests responsive while still exercising async paths. Default: 150ms.
    /// Ignored by real providers.
    /// </summary>
    public int MockMaxLatencyMs { get; set; } = 150;
}
