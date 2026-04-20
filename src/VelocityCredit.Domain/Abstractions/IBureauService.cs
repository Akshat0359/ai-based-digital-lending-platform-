using VelocityCredit.Domain.Enums;

namespace VelocityCredit.Domain.Abstractions;

/// <summary>
/// Input to <see cref="IBureauService.FetchScoreAsync"/>. These are the real
/// fields a bureau API consumes to look up a consumer record: PAN is the
/// hard key; name + DoB + mobile are disambiguators.
/// </summary>
/// <param name="BorrowerId">
/// The internal borrower id — passed so providers can echo it back in logs
/// and correlate tracing, but it is never sent upstream to real bureaus.
/// </param>
/// <param name="PanNumber">
/// 10-character PAN, upper-case. Required — bureau APIs cannot resolve a
/// consumer without it. Callers MUST validate / normalise before calling.
/// </param>
/// <param name="FullName">Borrower's full legal name.</param>
/// <param name="DateOfBirth">Borrower's date of birth (for match-score boosting).</param>
/// <param name="MobileNumber">
/// Borrower's registered mobile number (E.164 preferred). Used by the
/// bureau for additional match weight and OTP-based consumer consent in
/// real integrations.
/// </param>
public sealed record BureauCheckRequest(
    Guid BorrowerId,
    string PanNumber,
    string FullName,
    DateOnly DateOfBirth,
    string MobileNumber);

/// <summary>
/// Successful bureau response. The caller is responsible for persisting
/// both the borrower-facing score (via <c>Borrower.ApplyBureauScore</c>)
/// and the append-only <c>BureauCheckHistory</c> row.
/// </summary>
public sealed record BureauCheckResult
{
    /// <summary>Consumer credit score, clamped to the Indian CIBIL band [300, 900].</summary>
    public int Score { get; init; }

    /// <summary>Which provider/implementation produced the score.</summary>
    public BureauScoreSource Source { get; init; }

    /// <summary>Provider-assigned reference / inquiry id. Useful for supplier dispute resolution. Never null.</summary>
    public string ProviderReference { get; init; } = string.Empty;

    /// <summary>UTC time the bureau produced the score.</summary>
    public DateTime CheckedAtUtc { get; init; }

    /// <summary>How long this score is considered valid. 90 days is the industry default.</summary>
    public TimeSpan Validity { get; init; } = TimeSpan.FromDays(90);

    /// <summary>
    /// Raw provider payload serialised as JSON for the audit trail. May be
    /// null for providers that return no structured envelope (e.g. pure
    /// deterministic mocks).
    /// </summary>
    public string? RawResponseJson { get; init; }
}

/// <summary>
/// Abstraction over external credit-bureau providers (TransUnion CIBIL,
/// Experian, Equifax India, CRIF High Mark, or an internal mock).
/// <para>
/// The abstraction is deliberately narrow: fetch a score for a PAN + identity
/// triplet, return a structured result. Callers — not the provider — are
/// responsible for caching, persistence, event publishing, and transaction
/// management. This keeps providers stateless and swappable.
/// </para>
/// </summary>
public interface IBureauService
{
    /// <summary>
    /// Fetches a credit score from the bureau.
    /// </summary>
    /// <param name="request">The identity triplet to look up.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>
    /// A <see cref="BureauCheckResult"/> on success. On failure, the method
    /// throws <see cref="BureauCheckException"/> so handlers can classify the
    /// failure (retryable/permanent) and record a failure audit row.
    /// </returns>
    /// <exception cref="BureauCheckException">
    /// Thrown when the bureau is unreachable, authentication fails, the PAN
    /// is rejected as unknown, or the response is malformed.
    /// </exception>
    Task<BureauCheckResult> FetchScoreAsync(
        BureauCheckRequest request,
        CancellationToken cancellationToken = default);
}

/// <summary>
/// Signals a failure to obtain a bureau score. Wraps the underlying error
/// category so handlers can record structured failure-history rows.
/// </summary>
public sealed class BureauCheckException : Exception
{
    /// <summary>Error category for the audit trail and UX messaging.</summary>
    public BureauCheckFailureReason Reason { get; }

    public BureauCheckException(BureauCheckFailureReason reason, string message)
        : base(message)
    {
        Reason = reason;
    }

    public BureauCheckException(BureauCheckFailureReason reason, string message, Exception innerException)
        : base(message, innerException)
    {
        Reason = reason;
    }
}

/// <summary>Canonical failure categories from a bureau lookup.</summary>
public enum BureauCheckFailureReason
{
    /// <summary>Network / transport layer failure. Likely retryable.</summary>
    ProviderUnavailable = 0,

    /// <summary>Authentication/authorization with the provider failed.</summary>
    ProviderAuthFailure = 1,

    /// <summary>Provider rate-limited the caller.</summary>
    RateLimited = 2,

    /// <summary>Provider has no record matching the supplied PAN / identity.</summary>
    NoRecordFound = 3,

    /// <summary>Provider accepted the call but returned a malformed or unexpected payload.</summary>
    ProviderContractError = 4,

    /// <summary>Provider returned a score outside the expected [300, 900] band.</summary>
    InvalidScore = 5,

    /// <summary>A deliberate simulated failure from the mock provider (tests / demos only).</summary>
    SimulatedFailure = 6,
}
