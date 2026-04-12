namespace VelocityCredit.Domain.Enums;

/// <summary>Represents the lifecycle status of a loan.</summary>
public enum LoanStatus
{
    PendingDisbursement = 0,
    Active = 1,
    Closed = 2,
    DefaultedNPA = 3,
    WrittenOff = 4,
}
