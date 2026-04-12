using VelocityCredit.Domain.Common;
using VelocityCredit.Domain.Enums;

namespace VelocityCredit.Domain.Entities.Lending;

/// <summary>
/// Represents a borrower's loan application, progressing through a 4-step wizard.
/// PersonalInfoJson and FinancialInfoJson are auto-saved JSON blobs — validated only on Submit.
/// ApplicationNumber format: VC-{YYYYMMDD}-{sequence} (e.g., VC-20260412-00042).
/// </summary>
public class LoanApplication : BaseEntity
{
    // ── Identity ──────────────────────────────────────────────────────────────
    /// <summary>Human-readable number, e.g. VC-20260412-00042. Generated via DB sequence.</summary>
    public string ApplicationNumber { get; set; } = string.Empty;
    public Guid BorrowerId { get; set; }
    public Guid LoanProductId { get; set; }

    // ── Requested Terms ───────────────────────────────────────────────────────
    public decimal RequestedAmount { get; set; }
    public int RequestedTenureMonths { get; set; }
    public string Purpose { get; set; } = string.Empty;

    // ── Wizard State ──────────────────────────────────────────────────────────
    public ApplicationStatus Status { get; set; } = ApplicationStatus.Draft;
    /// <summary>Current wizard step (1–4). Updated by UpdateApplicationStepCommand.</summary>
    public int CurrentStep { get; set; } = 1;
    /// <summary>Auto-saved JSON blob from Step 1 (Personal Info). Not validated until Submit.</summary>
    public string? PersonalInfoJson { get; set; }
    /// <summary>Auto-saved JSON blob from Step 2 (Financial Info). Not validated until Submit.</summary>
    public string? FinancialInfoJson { get; set; }

    // ── Submission & Review ───────────────────────────────────────────────────
    public DateTime? SubmittedAt { get; set; }
    public string? ReviewedBy { get; set; }
    public DateTime? ReviewedAt { get; set; }
    public string? ReviewNotes { get; set; }
    public string? ApprovalConditions { get; set; }

    // ── Approval ──────────────────────────────────────────────────────────────
    public decimal? ApprovedAmount { get; set; }
    public int? ApprovedTenureMonths { get; set; }
    /// <summary>Approved applications expire 30 days after approval if not disbursed.</summary>
    public DateTime? ExpiresAt { get; set; }

    // ── Rejection ─────────────────────────────────────────────────────────────
    public string? RejectionReason { get; set; }

    // ── Cancellation ──────────────────────────────────────────────────────────
    public DateTime? CancelledAt { get; set; }
    public string? CancellationReason { get; set; }

    // ── Phase 4 Placeholder ───────────────────────────────────────────────────
    public Guid? CreditAssessmentId { get; set; }

    // ── Navigation ────────────────────────────────────────────────────────────
    public Borrower? Borrower { get; set; }
    public LoanProduct? LoanProduct { get; set; }
    public ICollection<ApplicationStatusHistory> StatusHistory { get; set; } = [];
    public ICollection<Document> Documents { get; set; } = [];
    public ICollection<Guarantor> Guarantors { get; set; } = [];

    // ── Domain Methods ────────────────────────────────────────────────────────

    /// <summary>
    /// Returns the effective status: Expired if Approved + past expiry, otherwise stored status.
    /// Never call this on a DB query — use the stored Status column for filtering.
    /// </summary>
    public ApplicationStatus GetEffectiveStatus() =>
        Status == ApplicationStatus.Approved && IsExpired()
            ? ApplicationStatus.Expired
            : Status;

    /// <summary>Returns true if an Approved application has passed its 30-day expiry window.</summary>
    public bool IsExpired() =>
        Status == ApplicationStatus.Approved && ExpiresAt.HasValue && ExpiresAt.Value < DateTime.UtcNow;

    /// <summary>Saves wizard step data (auto-save, minimal validation).</summary>
    public void UpdateStep(int stepNumber, string jsonData)
    {
        if (Status != ApplicationStatus.Draft)
            throw new InvalidOperationException("Cannot update a step on a non-Draft application.");

        CurrentStep = stepNumber;
        switch (stepNumber)
        {
            case 1: PersonalInfoJson = jsonData; break;
            case 2: FinancialInfoJson = jsonData; break;
            default: throw new ArgumentOutOfRangeException(nameof(stepNumber), "Step number must be 1 or 2.");
        }
    }

    /// <summary>Transitions Draft → Submitted. Full validation must happen before calling this.</summary>
    public void Submit()
    {
        EnsureValidTransition(ApplicationStatus.Submitted);
        Status = ApplicationStatus.Submitted;
        SubmittedAt = DateTime.UtcNow;
    }

    /// <summary>Transitions Submitted → UnderReview. Admin picks up the application.</summary>
    public void PickUpForReview(string adminUserId)
    {
        EnsureValidTransition(ApplicationStatus.UnderReview);
        Status = ApplicationStatus.UnderReview;
        ReviewedBy = adminUserId;
    }

    /// <summary>Transitions UnderReview → Approved. Admin-only.</summary>
    public void Approve(
        string adminUserId,
        string? notes,
        string? conditions,
        decimal? approvedAmount,
        int? approvedTenure)
    {
        EnsureValidTransition(ApplicationStatus.Approved);
        Status = ApplicationStatus.Approved;
        ReviewedBy = adminUserId;
        ReviewedAt = DateTime.UtcNow;
        ReviewNotes = notes;
        ApprovalConditions = conditions;
        ApprovedAmount = approvedAmount ?? RequestedAmount;
        ApprovedTenureMonths = approvedTenure ?? RequestedTenureMonths;
        ExpiresAt = DateTime.UtcNow.AddDays(30);
    }

    /// <summary>Transitions UnderReview → Rejected. Admin-only.</summary>
    public void Reject(string adminUserId, string reason, string? notes = null)
    {
        EnsureValidTransition(ApplicationStatus.Rejected);
        if (string.IsNullOrWhiteSpace(reason))
            throw new ArgumentException("Rejection reason is required.", nameof(reason));

        Status = ApplicationStatus.Rejected;
        ReviewedBy = adminUserId;
        ReviewedAt = DateTime.UtcNow;
        ReviewNotes = notes;
        RejectionReason = reason;
    }

    /// <summary>Transitions Draft/Submitted/Approved → Cancelled.</summary>
    public void Cancel(string? reason = null)
    {
        EnsureValidTransition(ApplicationStatus.Cancelled);
        Status = ApplicationStatus.Cancelled;
        CancelledAt = DateTime.UtcNow;
        CancellationReason = reason;
    }

    // ── State Machine Guard ───────────────────────────────────────────────────

    private static readonly Dictionary<ApplicationStatus, HashSet<ApplicationStatus>> AllowedTransitions = new()
    {
        [ApplicationStatus.Draft]       = [ApplicationStatus.Submitted, ApplicationStatus.Cancelled],
        [ApplicationStatus.Submitted]   = [ApplicationStatus.UnderReview, ApplicationStatus.Cancelled],
        [ApplicationStatus.UnderReview] = [ApplicationStatus.Approved, ApplicationStatus.Rejected],
        [ApplicationStatus.Approved]    = [ApplicationStatus.Cancelled],
        [ApplicationStatus.Rejected]    = [],
        [ApplicationStatus.Cancelled]   = [],
        [ApplicationStatus.Expired]     = [],
    };

    private void EnsureValidTransition(ApplicationStatus target)
    {
        if (!AllowedTransitions.TryGetValue(Status, out var allowed) || !allowed.Contains(target))
            throw new InvalidOperationException(
                $"Cannot transition application from '{Status}' to '{target}'.");
    }
}
