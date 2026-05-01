using VelocityCredit.Domain.Common;
using VelocityCredit.Domain.Enums;

namespace VelocityCredit.Domain.Entities.Lending;

/// <summary>
/// Represents an uploaded KYC or supporting document.
/// Files are stored with UUID names (never original filenames) to prevent path traversal.
/// Content-type is validated via magic bytes, NOT the Content-Type header.
/// </summary>
public class Document : BaseEntity
{
    // ── Ownership ─────────────────────────────────────────────────────────────
    /// <summary>ID of the owning entity (Borrower.Id or LoanApplication.Id).</summary>
    public Guid OwnerId { get; set; }
    public DocumentOwnerType OwnerType { get; set; }

    // ── Document Identity ─────────────────────────────────────────────────────
    public DocumentType DocumentType { get; set; }
    /// <summary>Original filename as uploaded by the user (for display only).</summary>
    public string FileName { get; set; } = string.Empty;
    /// <summary>UUID-based stored filename, e.g. "3f7a1c2d-....pdf". Never the original name.</summary>
    public string StoredFileName { get; set; } = string.Empty;
    public string ContentType { get; set; } = string.Empty;
    public long FileSizeBytes { get; set; }
    /// <summary>Relative storage path, e.g. "2026/04/3f7a1c2d-....pdf".</summary>
    public string StoragePath { get; set; } = string.Empty;

    // ── Verification ──────────────────────────────────────────────────────────
    public DocumentVerificationStatus VerificationStatus { get; set; } = DocumentVerificationStatus.Pending;
    public string? VerifiedBy { get; set; }
    public DateTime? VerifiedAt { get; set; }
    public string? RejectionReason { get; set; }

    // ── External Mirroring ────────────────────────────────────────────────────
    /// <summary>
    /// Razorpay document identifier (format <c>doc_xxx</c>) returned when the
    /// document is mirrored into Razorpay storage via the documents API.
    /// Required before the document can be referenced in dispute-evidence
    /// submissions (Phase 02 §14.4): the contest API rejects internal GUIDs.
    /// </summary>
    public string? RazorpayDocumentId { get; set; }

    // ── Domain Methods ────────────────────────────────────────────────────────

    /// <summary>Marks the document as verified by an admin.</summary>
    public void Verify(string adminUserId)
    {
        if (VerificationStatus == DocumentVerificationStatus.Verified)
            throw new InvalidOperationException("Document is already verified.");

        VerificationStatus = DocumentVerificationStatus.Verified;
        VerifiedBy = adminUserId;
        VerifiedAt = DateTime.UtcNow;
        RejectionReason = null;
    }

    /// <summary>Marks the document as rejected by an admin, with a reason.</summary>
    public void Reject(string adminUserId, string reason)
    {
        if (string.IsNullOrWhiteSpace(reason))
            throw new ArgumentException("Rejection reason is required.", nameof(reason));

        VerificationStatus = DocumentVerificationStatus.Rejected;
        VerifiedBy = adminUserId;
        VerifiedAt = DateTime.UtcNow;
        RejectionReason = reason;
    }
}
