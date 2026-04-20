using VelocityCredit.Domain.Enums;

namespace VelocityCredit.Contracts.Lending;

// ── DTOs ─────────────────────────────────────────────────────────────────────

/// <summary>Full borrower profile returned by the API.</summary>
public sealed class BorrowerProfileDto
{
    public Guid Id { get; init; }
    public Guid UserId { get; init; }

    // Personal
    public string FirstName { get; init; } = string.Empty;
    public string LastName { get; init; } = string.Empty;
    public DateOnly DateOfBirth { get; init; }
    public Gender Gender { get; init; }
    public int Age { get; init; }

    // Government IDs (PAN masked for non-admin)
    public string PanNumber { get; init; } = string.Empty;
    public string AadhaarLastFourDigits { get; init; } = string.Empty;

    // Contact
    public string PhoneNumber { get; init; } = string.Empty;
    public string Email { get; init; } = string.Empty;

    // Address
    public string AddressLine1 { get; init; } = string.Empty;
    public string? AddressLine2 { get; init; }
    public string City { get; init; } = string.Empty;
    public string State { get; init; } = string.Empty;
    public string PinCode { get; init; } = string.Empty;

    // Employment
    public EmploymentType EmploymentType { get; init; }
    public string? EmployerName { get; init; }
    public decimal MonthlyIncome { get; init; }
    public decimal ExistingEmiAmount { get; init; }
    public int? CibilScore { get; init; }

    // Bureau-score provenance — populated alongside CibilScore when the
    // score was fetched from / supplied by a bureau. All null when
    // CibilScore is null.
    public BureauScoreSource? CibilScoreSource { get; init; }
    public DateTime? CibilScoreCheckedAtUtc { get; init; }
    public DateTime? CibilScoreExpiresAtUtc { get; init; }
    public string? CibilScoreProviderReference { get; init; }

    // KYC
    public KycStatus KycStatus { get; init; }
    public DateTime? KycSubmittedAt { get; init; }
    public DateTime? KycVerifiedAt { get; init; }
    public string? KycRejectionReason { get; init; }

    public byte[] RowVersion { get; init; } = [];
}

// ── Request Types ─────────────────────────────────────────────────────────────

/// <summary>Request body for creating a new borrower profile.</summary>
public sealed class CreateBorrowerProfileRequest
{
    public string FirstName { get; init; } = string.Empty;
    public string LastName { get; init; } = string.Empty;
    public DateOnly DateOfBirth { get; init; }
    public Gender Gender { get; init; }

    public string PanNumber { get; init; } = string.Empty;
    /// <summary>Full 12-digit Aadhaar — hashed immediately; never persisted in plaintext.</summary>
    public string AadhaarNumber { get; init; } = string.Empty;

    public string PhoneNumber { get; init; } = string.Empty;
    public string Email { get; init; } = string.Empty;

    public string AddressLine1 { get; init; } = string.Empty;
    public string? AddressLine2 { get; init; }
    public string City { get; init; } = string.Empty;
    public string State { get; init; } = string.Empty;
    public string PinCode { get; init; } = string.Empty;

    public EmploymentType EmploymentType { get; init; }
    public string? EmployerName { get; init; }
    public decimal MonthlyIncome { get; init; }
    public decimal ExistingEmiAmount { get; init; }
}

/// <summary>Request body for updating an existing borrower profile.</summary>
public sealed class UpdateBorrowerProfileRequest
{
    public string FirstName { get; init; } = string.Empty;
    public string LastName { get; init; } = string.Empty;
    public DateOnly DateOfBirth { get; init; }
    public Gender Gender { get; init; }

    public string PhoneNumber { get; init; } = string.Empty;
    public string Email { get; init; } = string.Empty;

    public string AddressLine1 { get; init; } = string.Empty;
    public string? AddressLine2 { get; init; }
    public string City { get; init; } = string.Empty;
    public string State { get; init; } = string.Empty;
    public string PinCode { get; init; } = string.Empty;

    public EmploymentType EmploymentType { get; init; }
    public string? EmployerName { get; init; }
    public decimal MonthlyIncome { get; init; }
    public decimal ExistingEmiAmount { get; init; }

    public byte[] RowVersion { get; init; } = [];
}

/// <summary>Request body for admin KYC rejection.</summary>
public sealed class RejectKycRequest
{
    public string RejectionReason { get; init; } = string.Empty;
}

// ── Admin Summary DTO ─────────────────────────────────────────────────────────

/// <summary>
/// Compact borrower summary used by the admin KYC queue.
/// Includes just the fields needed to render the list without leaking
/// full address, hashed Aadhaar, etc.
/// </summary>
public sealed class BorrowerSummaryDto
{
    public Guid Id { get; init; }
    public Guid UserId { get; init; }
    public string FullName { get; init; } = string.Empty;
    public string Email { get; init; } = string.Empty;
    public string PhoneNumber { get; init; } = string.Empty;
    public string PanNumber { get; init; } = string.Empty;
    public string City { get; init; } = string.Empty;
    public string State { get; init; } = string.Empty;
    public KycStatus KycStatus { get; init; }
    public DateTime? KycSubmittedAt { get; init; }
    public DateTime? KycVerifiedAt { get; init; }
    public string? KycRejectionReason { get; init; }
    public decimal MonthlyIncome { get; init; }
    public int? CibilScore { get; init; }
    public BureauScoreSource? CibilScoreSource { get; init; }
    public DateTime? CibilScoreCheckedAtUtc { get; init; }
    public DateTime? CibilScoreExpiresAtUtc { get; init; }
    public DateTime CreatedAtUtc { get; init; }
}
