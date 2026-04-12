namespace VelocityCredit.Domain.Enums;

/// <summary>Represents the payment status of a single EMI installment.</summary>
public enum EmiStatus
{
    Upcoming = 0,
    Due = 1,
    Overdue = 2,
    Paid = 3,
    PartiallyPaid = 4,
    Waived = 5,
}
