namespace VelocityCredit.Domain.Enums;

/// <summary>Represents the lifecycle status of an e-NACH auto-debit mandate.</summary>
public enum MandateStatus
{
    /// <summary>Mandate created, awaiting user authorization.</summary>
    Created = 0,

    /// <summary>User completed e-mandate auth (OTP/debit).</summary>
    Authenticated = 1,

    /// <summary>Mandate is live — auto-debits will occur.</summary>
    Active = 2,

    /// <summary>Temporarily suspended.</summary>
    Paused = 3,

    /// <summary>Permanently cancelled (by user or system).</summary>
    Cancelled = 4,

    /// <summary>Mandate expired (loan closed).</summary>
    Expired = 5,
}
