namespace VelocityCredit.Domain.Enums;

/// <summary>Status of an anomaly alert.</summary>
public enum AlertStatus
{
    New = 0,
    Viewed = 1,
    Dismissed = 2,
    Investigated = 3   // Admin-escalated
}
