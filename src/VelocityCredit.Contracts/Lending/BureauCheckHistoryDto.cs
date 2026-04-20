using VelocityCredit.Domain.Enums;

namespace VelocityCredit.Contracts.Lending;

/// <summary>
/// Admin-only response row for
/// <c>GET /api/v{version}/borrower/bureau-check/{borrowerId}/history</c>.
/// Mirrors one <c>BureauCheckHistory</c> entity — success or failure —
/// for operator dashboards and dispute resolution.
/// </summary>
public sealed class BureauCheckHistoryDto
{
    /// <summary>History row id (primary key).</summary>
    public Guid Id { get; init; }

    /// <summary>Borrower the enquiry was made against.</summary>
    public Guid BorrowerId { get; init; }

    /// <summary>
    /// <c>true</c> when the provider returned a valid score; <c>false</c>
    /// for failures (in which case <see cref="FailureReason"/> and
    /// <see cref="ErrorMessage"/> are populated).
    /// </summary>
    public bool IsSuccess { get; init; }

    /// <summary>Score returned by the provider (nullable on failure).</summary>
    public int? Score { get; init; }

    /// <summary>Provider that produced — or was attempted for — the score.</summary>
    public BureauScoreSource Source { get; init; }

    /// <summary>Provider-assigned inquiry / reference id (nullable on pre-contact failures).</summary>
    public string? ProviderReference { get; init; }

    /// <summary>UTC time the provider was contacted (or the attempt started for failures).</summary>
    public DateTime CheckedAtUtc { get; init; }

    /// <summary>
    /// Score validity window, expressed in days for callers that do not
    /// parse <see cref="TimeSpan"/>. Null for failure rows.
    /// </summary>
    public double? ValidityDays { get; init; }

    /// <summary>Failure category (as enum name); null on success.</summary>
    public string? FailureReason { get; init; }

    /// <summary>Human-readable failure message; null on success.</summary>
    public string? ErrorMessage { get; init; }
}
