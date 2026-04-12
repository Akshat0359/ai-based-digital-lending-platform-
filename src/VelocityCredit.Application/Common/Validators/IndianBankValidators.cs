using FluentValidation;

namespace VelocityCredit.Application.Common.Validators;

/// <summary>
/// FluentValidation extension methods for Indian banking field validation.
/// Reusable across any validator that needs IFSC or bank account number checks.
/// </summary>
public static class IndianBankValidators
{
    private const string IfscPattern = @"^[A-Z]{4}0[A-Z0-9]{6}$";

    /// <summary>
    /// Validates that the string is a well-formed Indian IFSC code (11 characters: 4 letters + 0 + 6 alphanumeric).
    /// </summary>
    public static IRuleBuilderOptions<T, string> ValidIndianIfsc<T>(
        this IRuleBuilder<T, string> ruleBuilder)
    {
        return ruleBuilder
            .NotEmpty().WithMessage("IFSC code is required")
            .Matches(IfscPattern).WithMessage(
                "IFSC code must be 11 characters: 4 letters + 0 + 6 alphanumeric");
    }

    /// <summary>
    /// Validates that the string is a well-formed Indian bank account number (9-18 digits).
    /// </summary>
    public static IRuleBuilderOptions<T, string> ValidBankAccountNumber<T>(
        this IRuleBuilder<T, string> ruleBuilder)
    {
        return ruleBuilder
            .NotEmpty().WithMessage("Bank account number is required")
            .Matches(@"^\d{9,18}$").WithMessage(
                "Bank account number must be 9-18 digits");
    }
}
