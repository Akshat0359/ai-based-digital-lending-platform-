using VelocityCredit.Domain.Common;
using VelocityCredit.Domain.Entities.Lending;

namespace VelocityCredit.Domain.Entities.AI;

/// <summary>
/// Stores AI-generated loan product recommendations for a borrower.
/// Recommendations expire after a configurable period (default 24 hours).
/// Maximum 4 recommendations (one per product type), sorted by probability descending.
/// </summary>
public class LoanRecommendation : BaseEntity
{
    // ── Relationships ─────────────────────────────────────────────────────────
    public Guid BorrowerId { get; set; }

    // ── Recommendations ───────────────────────────────────────────────────────
    /// <summary>
    /// JSON array of RecommendationItem objects.
    /// Each item contains LoanProductId, ProductCode, Probability, IsEligible,
    /// IneligibilityReason, and Reasoning.
    /// </summary>
    public string Recommendations { get; set; } = "[]";

    // ── Model Metadata ────────────────────────────────────────────────────────
    public string ModelVersion { get; set; } = string.Empty;
    public string ModelName { get; set; } = string.Empty;

    // ── Audit ─────────────────────────────────────────────────────────────────
    public DateTimeOffset GeneratedAt { get; set; }

    /// <summary>Recommendations valid until this time (default: GeneratedAt + 24 hours).</summary>
    public DateTimeOffset ExpiresAt { get; set; }

    // ── Navigation Properties ─────────────────────────────────────────────────
    public Borrower? Borrower { get; set; }

    // ── Domain Methods ────────────────────────────────────────────────────────

    /// <summary>Returns true if the recommendations have not expired.</summary>
    public bool IsValid() => DateTimeOffset.UtcNow < ExpiresAt;

    /// <summary>Returns true if the recommendations have not expired relative to a given time.</summary>
    public bool IsValidAt(DateTimeOffset referenceTime) => referenceTime < ExpiresAt;

    /// <summary>
    /// Creates a new recommendation with standard expiry.
    /// </summary>
    public static LoanRecommendation Create(
        Guid borrowerId,
        string recommendationsJson,
        string modelVersion,
        string modelName,
        int expiryHours = 24)
    {
        var now = DateTimeOffset.UtcNow;
        return new LoanRecommendation
        {
            BorrowerId = borrowerId,
            Recommendations = recommendationsJson,
            ModelVersion = modelVersion,
            ModelName = modelName,
            GeneratedAt = now,
            ExpiresAt = now.AddHours(expiryHours)
        };
    }
}
