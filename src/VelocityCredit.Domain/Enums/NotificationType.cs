namespace VelocityCredit.Domain.Enums;

/// <summary>Classifies the purpose of a notification.</summary>
public enum NotificationType
{
    PaymentConfirmation = 0,
    PaymentFailed = 1,
    /// <summary>Sent 3 days before due date.</summary>
    EmiReminder = 2,
    /// <summary>Sent day after due date.</summary>
    OverdueAlert = 3,
    DisbursementConfirmation = 4,
    LoanClosed = 5,
    AutoDebitSetup = 6,
    AutoDebitFailed = 7,
    StatementParsed = 8,
    /// <summary>Sent when a borrower's bureau score has just been refreshed.</summary>
    BureauCheckCompleted = 9,
}
