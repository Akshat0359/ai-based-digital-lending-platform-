namespace VelocityCredit.Domain.Enums;

/// <summary>Represents the KYC verification status of a borrower.</summary>
public enum KycStatus
{
    Pending = 0,
    Submitted = 1,
    Verified = 2,
    Rejected = 3,
}
