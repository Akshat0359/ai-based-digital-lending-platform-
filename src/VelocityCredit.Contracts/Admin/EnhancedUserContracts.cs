using VelocityCredit.Domain.Enums;

namespace VelocityCredit.Contracts.Admin;

/// <summary>
/// Detailed user information for admin management, including loan and risk data.
/// </summary>
public record UserDetailDto
{
    /// <summary>User identifier.</summary>
    public Guid Id { get; init; }

    /// <summary>Full name of the user.</summary>
    public string FullName { get; init; } = null!;

    /// <summary>Email address of the user.</summary>
    public string Email { get; init; } = null!;

    /// <summary>Phone number, if provided.</summary>
    public string? Phone { get; init; }

    /// <summary>Current KYC verification status.</summary>
    public KycStatus KycStatus { get; init; }

    /// <summary>Whether the user account is active.</summary>
    public bool IsActive { get; init; }

    /// <summary>Timestamp when the user registered.</summary>
    public DateTime RegisteredAt { get; init; }

    /// <summary>Timestamp of the user's last login, if any.</summary>
    public DateTime? LastLoginAt { get; init; }

    /// <summary>Total number of loans associated with this user.</summary>
    public int LoanCount { get; init; }

    /// <summary>Number of currently active loans.</summary>
    public int ActiveLoanCount { get; init; }

    /// <summary>Total outstanding loan amount across all active loans.</summary>
    public decimal TotalOutstanding { get; init; }

    /// <summary>Latest AI-assessed risk level, if available.</summary>
    public RiskLevel? LatestRiskLevel { get; init; }

    /// <summary>Latest AI-generated velocity score, if available.</summary>
    public decimal? LatestVelocityScore { get; init; }
}
