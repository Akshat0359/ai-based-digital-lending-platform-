namespace VelocityCredit.Domain.Enums;

/// <summary>Classifies a bank transaction as credit (income) or debit (expense).</summary>
public enum TransactionType
{
    /// <summary>Money in (income).</summary>
    Credit = 0,

    /// <summary>Money out (expense).</summary>
    Debit = 1,
}
