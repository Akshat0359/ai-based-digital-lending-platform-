namespace VelocityCredit.Domain.Enums;

/// <summary>
/// Represents the lifecycle status of a loan application.
/// Note: <see cref="Expired"/> is a virtual status — it is NEVER stored in the database.
/// It is computed at query time when Status == Approved and ExpiresAt &lt; DateTime.UtcNow.
/// </summary>
public enum ApplicationStatus
{
    Draft = 0,
    Submitted = 1,
    UnderReview = 2,
    Approved = 3,
    Rejected = 4,
    Cancelled = 5,

    /// <summary>
    /// Virtual status only — computed at query time. Never persisted.
    /// An Approved application whose ExpiresAt is in the past.
    /// </summary>
    Expired = 6,
}
