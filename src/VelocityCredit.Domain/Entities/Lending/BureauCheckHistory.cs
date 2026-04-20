using VelocityCredit.Domain.Abstractions;
using VelocityCredit.Domain.Common;
using VelocityCredit.Domain.Enums;

namespace VelocityCredit.Domain.Entities.Lending;

/// <summary>
/// Append-only audit row for a bureau score fetch attempt (success or failure).
/// One row is written per <c>RunBureauCheckCommand</c> invocation that
/// actually contacts a provider (cache-hits are not persisted here).
/// </summary>
/// <remarks>
/// <para>
/// Regulators and internal finance auditors require a defensible trail for
/// every bureau enquiry — including the exact inquiry id returned by the
/// provider and the raw payload — so disputes can be resolved after the
/// fact.
/// </para>
/// <para>
/// "Append-only" is a convention enforced by the application layer:
/// <c>RunBureauCheckCommandHandler</c> only ever calls <c>AddAsync</c> on
/// <c>IBureauCheckHistoryRepository</c>, never <c>UpdateAsync</c> or any
/// delete path, so rows are created exclusively. The entity does inherit
/// from <see cref="BaseEntity"/> (it therefore participates in the soft-delete
/// and <c>RowVersion</c> infrastructure shared by the rest of the aggregate),
/// but no handler in this codebase mutates or soft-deletes an audit row.
/// Operators requiring strict immutability should enforce it at the
/// database layer with a trigger or deny-list permission.
/// </para>
/// <para>
/// No PII (PAN, Aadhaar, phone) is stored here. Auditors can join to
/// <c>Borrowers</c> via <see cref="BorrowerId"/> when authorised.
/// </para>
/// </remarks>
public class BureauCheckHistory : BaseEntity
{
    /// <summary>FK to <see cref="Borrower"/>.</summary>
    public Guid BorrowerId { get; set; }

    /// <summary>Did the fetch succeed?</summary>
    public bool IsSuccess { get; set; }

    /// <summary>
    /// The bureau score returned when <see cref="IsSuccess"/> is true; null otherwise.
    /// Intentionally nullable (not 0-sentinel) so a failure row is never
    /// mis-read as "score = 0".
    /// </summary>
    public int? Score { get; set; }

    /// <summary>Which provider produced the score (or would have, if the call failed).</summary>
    public BureauScoreSource Source { get; set; }

    /// <summary>Provider-assigned reference / inquiry id (null for failures that never reached the provider).</summary>
    public string? ProviderReference { get; set; }

    /// <summary>UTC time the bureau was contacted (or the attempt started if contact failed).</summary>
    public DateTime CheckedAtUtc { get; set; }

    /// <summary>How long the score returned by this fetch is considered valid. Null for failures.</summary>
    public TimeSpan? Validity { get; set; }

    /// <summary>Raw provider payload or a structured note (for admin manual overrides).</summary>
    public string? RawResponseJson { get; set; }

    /// <summary>Failure category — populated only when <see cref="IsSuccess"/> is false.</summary>
    public BureauCheckFailureReason? FailureReason { get; set; }

    /// <summary>Human-readable failure message — populated only when <see cref="IsSuccess"/> is false.</summary>
    public string? ErrorMessage { get; set; }

    /// <summary>
    /// Factory for a successful fetch.
    /// </summary>
    public static BureauCheckHistory ForSuccess(Guid borrowerId, BureauCheckResult result) => new()
    {
        BorrowerId = borrowerId,
        IsSuccess = true,
        Score = result.Score,
        Source = result.Source,
        ProviderReference = result.ProviderReference,
        CheckedAtUtc = result.CheckedAtUtc,
        Validity = result.Validity,
        RawResponseJson = result.RawResponseJson,
    };

    /// <summary>
    /// Factory for a failed fetch. <paramref name="attemptedAtUtc"/> is the
    /// time the handler started the call (not some provider-side timestamp,
    /// which may not exist).
    /// </summary>
    public static BureauCheckHistory ForFailure(
        Guid borrowerId,
        BureauScoreSource source,
        BureauCheckFailureReason reason,
        string errorMessage,
        DateTime attemptedAtUtc,
        string? rawResponseJson = null) => new()
        {
            BorrowerId = borrowerId,
            IsSuccess = false,
            Source = source,
            CheckedAtUtc = attemptedAtUtc,
            FailureReason = reason,
            ErrorMessage = errorMessage,
            RawResponseJson = rawResponseJson,
        };
}
