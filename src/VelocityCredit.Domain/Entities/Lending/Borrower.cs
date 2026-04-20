using VelocityCredit.Domain.Common;
using VelocityCredit.Domain.Enums;

namespace VelocityCredit.Domain.Entities.Lending;

/// <summary>
/// Represents a registered borrower's profile, KYC data, and employment information.
/// One-to-one with ApplicationUser — created when the user navigates to /onboarding/kyc.
/// </summary>
/// <remarks>
/// Security: Aadhaar is NEVER stored in plaintext. Only SHA-256(aadhaar + salt) is stored.
/// PAN is stored in plaintext (needed for lookups) but masked in non-essential responses.
/// </remarks>
public class Borrower : BaseEntity
{
    // ── Identity ──────────────────────────────────────────────────────────────
    public Guid UserId { get; set; }

    // ── Personal Information ──────────────────────────────────────────────────
    public string FirstName { get; set; } = string.Empty;
    public string LastName { get; set; } = string.Empty;
    public DateOnly DateOfBirth { get; set; }
    public Gender Gender { get; set; }

    // ── Government IDs ────────────────────────────────────────────────────────
    /// <summary>10-character PAN. Regex: ^[A-Z]{3}[PCHABGJLFT][A-Z][0-9]{4}[A-Z]$</summary>
    public string PanNumber { get; set; } = string.Empty;

    /// <summary>SHA-256 hash of (AadhaarNumber + per-application salt). NEVER the raw number.</summary>
    public string AadhaarNumberHash { get; set; } = string.Empty;

    /// <summary>Last 4 digits of the Aadhaar number for display purposes only.</summary>
    public string AadhaarLastFourDigits { get; set; } = string.Empty;

    // ── Contact Information ───────────────────────────────────────────────────
    /// <summary>Format: +91XXXXXXXXXX (Indian mobile number).</summary>
    public string PhoneNumber { get; set; } = string.Empty;
    public string Email { get; set; } = string.Empty;

    // ── Address ───────────────────────────────────────────────────────────────
    public string AddressLine1 { get; set; } = string.Empty;
    public string? AddressLine2 { get; set; }
    public string City { get; set; } = string.Empty;
    public string State { get; set; } = string.Empty;
    /// <summary>6-digit Indian PIN code. Regex: ^[1-9][0-9]{5}$</summary>
    public string PinCode { get; set; } = string.Empty;

    // ── Employment ────────────────────────────────────────────────────────────
    public EmploymentType EmploymentType { get; set; }
    /// <summary>Required when EmploymentType == Salaried.</summary>
    public string? EmployerName { get; set; }
    public decimal MonthlyIncome { get; set; }
    public decimal ExistingEmiAmount { get; set; }

    // ── Credit ────────────────────────────────────────────────────────────────
    /// <summary>
    /// CIBIL score range: 300–900. Null until fetched from bureau.
    /// <para>
    /// Writes SHOULD go through <see cref="ApplyBureauScore"/> so that
    /// provenance metadata (<see cref="CibilScoreSource"/>,
    /// <see cref="CibilScoreCheckedAtUtc"/>, <see cref="CibilScoreExpiresAtUtc"/>,
    /// <see cref="CibilScoreProviderReference"/>) stay consistent with the
    /// score itself. The setter remains public for EF materialisation only.
    /// </para>
    /// </summary>
    public int? CibilScore { get; set; }

    /// <summary>Origin of the currently stored <see cref="CibilScore"/>. Null iff <see cref="CibilScore"/> is null.</summary>
    public BureauScoreSource? CibilScoreSource { get; set; }

    /// <summary>UTC time the bureau returned the currently stored score. Null iff <see cref="CibilScore"/> is null.</summary>
    public DateTime? CibilScoreCheckedAtUtc { get; set; }

    /// <summary>
    /// UTC time at which the stored score is considered stale and should be
    /// re-fetched. Defaults to <see cref="CibilScoreCheckedAtUtc"/> + 90 days
    /// but the exact validity is provider-supplied via
    /// <see cref="BureauCheckResult.Validity"/>.
    /// </summary>
    public DateTime? CibilScoreExpiresAtUtc { get; set; }

    /// <summary>
    /// Provider-assigned inquiry / reference id for the currently stored
    /// score. Needed for supplier dispute resolution.
    /// </summary>
    public string? CibilScoreProviderReference { get; set; }

    // ── KYC ───────────────────────────────────────────────────────────────────
    public KycStatus KycStatus { get; set; } = KycStatus.Pending;
    public DateTime? KycSubmittedAt { get; set; }
    public DateTime? KycVerifiedAt { get; set; }
    public string? KycVerifiedBy { get; set; }
    public string? KycRejectionReason { get; set; }

    // ── Domain Methods ────────────────────────────────────────────────────────

    /// <summary>
    /// Transitions KYC from Pending or Rejected → Submitted.
    /// Rejected borrowers may re-submit (Rejected → Pending is allowed per spec).
    /// </summary>
    public void SubmitKyc()
    {
        if (KycStatus != KycStatus.Pending && KycStatus != KycStatus.Rejected)
            throw new InvalidOperationException(
                $"Cannot submit KYC from status '{KycStatus}'. Only Pending or Rejected borrowers may submit.");

        KycStatus = KycStatus.Submitted;
        KycSubmittedAt = DateTime.UtcNow;
        KycRejectionReason = null;
    }

    /// <summary>Transitions KYC from Submitted → Verified. Admin-only operation.</summary>
    public void VerifyKyc(string adminUserId)
    {
        if (KycStatus != KycStatus.Submitted)
            throw new InvalidOperationException(
                $"Cannot verify KYC from status '{KycStatus}'. KYC must be Submitted first.");

        KycStatus = KycStatus.Verified;
        KycVerifiedAt = DateTime.UtcNow;
        KycVerifiedBy = adminUserId;
        KycRejectionReason = null;
    }

    /// <summary>Transitions KYC from Submitted → Rejected. Admin-only operation.</summary>
    public void RejectKyc(string adminUserId, string reason)
    {
        if (KycStatus != KycStatus.Submitted)
            throw new InvalidOperationException(
                $"Cannot reject KYC from status '{KycStatus}'. KYC must be Submitted first.");

        if (string.IsNullOrWhiteSpace(reason))
            throw new ArgumentException("Rejection reason is required.", nameof(reason));

        KycStatus = KycStatus.Rejected;
        KycVerifiedBy = adminUserId;
        KycRejectionReason = reason;
    }

    /// <summary>
    /// Returns true if this borrower is eligible to apply for a loan.
    /// Requires KYC to be Verified.
    /// </summary>
    public bool CanApplyForLoan() => KycStatus == KycStatus.Verified;

    /// <summary>
    /// Calculates the borrower's age in years as of today.
    /// Leap-safe: does NOT use DayOfYear (off-by-one across leap year boundaries).
    /// </summary>
    public int GetAge()
    {
        var today = DateOnly.FromDateTime(DateTime.UtcNow);
        int age = today.Year - DateOfBirth.Year;
        if (today.Month < DateOfBirth.Month ||
            (today.Month == DateOfBirth.Month && today.Day < DateOfBirth.Day))
            age--;
        return age;
    }

    // ── Bureau score management ───────────────────────────────────────────────

    /// <summary>Lowest valid Indian CIBIL-band score.</summary>
    public const int MinCibilScore = 300;

    /// <summary>Highest valid Indian CIBIL-band score.</summary>
    public const int MaxCibilScore = 900;

    /// <summary>
    /// Atomically persists a bureau-returned score together with its full
    /// provenance envelope. Handlers MUST use this method rather than
    /// mutating <see cref="CibilScore"/> directly so the four provenance
    /// fields can never drift out of sync with the score.
    /// </summary>
    /// <param name="score">Score in the [<see cref="MinCibilScore"/>, <see cref="MaxCibilScore"/>] band.</param>
    /// <param name="source">Provider that produced this score.</param>
    /// <param name="checkedAtUtc">UTC timestamp of when the provider produced it.</param>
    /// <param name="validity">How long the score is considered valid.</param>
    /// <param name="providerReference">Provider-assigned inquiry id (null allowed).</param>
    /// <exception cref="ArgumentOutOfRangeException">Score outside the CIBIL band.</exception>
    /// <exception cref="ArgumentException"><paramref name="validity"/> is non-positive.</exception>
    public void ApplyBureauScore(
        int score,
        BureauScoreSource source,
        DateTime checkedAtUtc,
        TimeSpan validity,
        string? providerReference)
    {
        if (score < MinCibilScore || score > MaxCibilScore)
            throw new ArgumentOutOfRangeException(
                nameof(score),
                score,
                $"CIBIL score must be within [{MinCibilScore}, {MaxCibilScore}].");

        if (validity <= TimeSpan.Zero)
            throw new ArgumentException("Validity must be positive.", nameof(validity));

        // Normalise to UTC so downstream callers can compare without guessing
        // the source Kind.
        var checkedAt = checkedAtUtc.Kind switch
        {
            DateTimeKind.Utc => checkedAtUtc,
            DateTimeKind.Local => checkedAtUtc.ToUniversalTime(),
            _ => DateTime.SpecifyKind(checkedAtUtc, DateTimeKind.Utc),
        };

        CibilScore = score;
        CibilScoreSource = source;
        CibilScoreCheckedAtUtc = checkedAt;
        CibilScoreExpiresAtUtc = checkedAt.Add(validity);
        CibilScoreProviderReference = providerReference;
    }

    /// <summary>
    /// Returns true if the stored bureau score has a complete provenance
    /// envelope (<see cref="CibilScore"/>, <see cref="CibilScoreSource"/>,
    /// <see cref="CibilScoreCheckedAtUtc"/>, and <see cref="CibilScoreExpiresAtUtc"/>
    /// all populated) AND has not yet passed its expiry. Missing any
    /// provenance field is treated as "not valid" so callers never see a
    /// partially-populated state and legacy rows predating the bureau
    /// migration are forced through a fresh bureau check.
    /// </summary>
    /// <param name="asOfUtc">Reference timestamp; defaults to <c>DateTime.UtcNow</c>.</param>
    public bool HasValidBureauScore(DateTime? asOfUtc = null)
    {
        if (CibilScore is null
            || CibilScoreSource is null
            || CibilScoreCheckedAtUtc is null
            || CibilScoreExpiresAtUtc is null)
        {
            return false;
        }

        var now = asOfUtc ?? DateTime.UtcNow;
        return CibilScoreExpiresAtUtc.Value > now;
    }
}
