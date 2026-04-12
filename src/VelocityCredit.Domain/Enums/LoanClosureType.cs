namespace VelocityCredit.Domain.Enums;

/// <summary>Indicates how a loan was closed.</summary>
public enum LoanClosureType
{
    FullPayment = 0,
    Foreclosure = 1,
    WriteOff = 2,
}
