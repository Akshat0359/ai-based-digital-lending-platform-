using System.ComponentModel;
using Microsoft.SemanticKernel;

namespace VelocityCredit.Infrastructure.AI.Chatbot.Plugins;

/// <summary>
/// Semantic Kernel plugin for EMI calculations.
/// Pure math, no external dependencies.
/// </summary>
public sealed class EmiCalculatorPlugin
{
    /// <summary>
    /// Calculates the Equated Monthly Installment (EMI) for a loan.
    /// Formula: EMI = P × r × (1+r)^n / ((1+r)^n - 1)
    /// </summary>
    [KernelFunction("calculate_emi")]
    [Description("Calculate EMI (Equated Monthly Installment) for a loan given principal, annual interest rate, and tenure in months")]
    public string CalculateEmi(
        [Description("Loan principal amount in INR")] decimal principal,
        [Description("Annual interest rate as percentage (e.g., 12.5 for 12.5%)")] decimal annualRatePercent,
        [Description("Loan tenure in months")] int tenureMonths)
    {
        if (principal <= 0 || annualRatePercent <= 0 || tenureMonths <= 0)
            return "Invalid input: all values must be positive.";

        var monthlyRate = annualRatePercent / 100m / 12m;
        var power = (decimal)Math.Pow((double)(1 + monthlyRate), tenureMonths);
        var emi = principal * monthlyRate * power / (power - 1);
        var totalPayable = emi * tenureMonths;
        var totalInterest = totalPayable - principal;

        return $"EMI: ₹{emi:N0} | " +
               $"Total Payable: ₹{totalPayable:N0} | " +
               $"Total Interest: ₹{totalInterest:N0} | " +
               $"Principal: ₹{principal:N0} | " +
               $"Rate: {annualRatePercent}% p.a. | " +
               $"Tenure: {tenureMonths} months";
    }
}
