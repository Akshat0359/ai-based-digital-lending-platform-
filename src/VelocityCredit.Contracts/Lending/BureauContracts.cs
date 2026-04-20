using VelocityCredit.Domain.Enums;

namespace VelocityCredit.Contracts.Lending;

/// <summary>
/// Result returned by <c>POST /api/v{version}/borrower/bureau-check</c>.
/// Mirrors the persisted provenance envelope so the caller can render
/// score, source badge, and staleness without a follow-up profile fetch.
/// </summary>
public sealed class BureauCheckResultDto
{
    /// <summary>Borrower whose score was (re-)fetched.</summary>
    public Guid BorrowerId { get; init; }

    /// <summary>CIBIL-band score [300, 900].</summary>
    public int Score { get; init; }

    /// <summary>
    /// Provider that produced the score, rendered as the enum name
    /// (<c>Bureau</c>, <c>Mock</c>, <c>AdminManual</c>).
    /// </summary>
    public BureauScoreSource Source { get; init; }

    /// <summary>UTC timestamp of the bureau response.</summary>
    public DateTimeOffset CheckedAt { get; init; }

    /// <summary>UTC timestamp at which the score is considered stale and should be re-fetched.</summary>
    public DateTimeOffset ExpiresAt { get; init; }

    /// <summary>Provider-assigned inquiry / reference id.</summary>
    public string? ProviderReference { get; init; }

    /// <summary>
    /// True when the handler short-circuited on a still-valid cached score
    /// rather than contacting the provider. Clients can use this to render
    /// a "no refresh needed" hint.
    /// </summary>
    public bool FromCache { get; init; }
}
