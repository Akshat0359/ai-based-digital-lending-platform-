using FluentValidation;
using VelocityCredit.Application.Lending.Commands.Guarantor;

namespace VelocityCredit.Application.Lending.Validators;

/// <summary>Validates <see cref="AddGuarantorCommand"/> inputs.</summary>
public class AddGuarantorCommandValidator : AbstractValidator<AddGuarantorCommand>
{
    // Indian mobile: 10 digits, starts with 6-9
    private static readonly System.Text.RegularExpressions.Regex PhoneRegex =
        new(@"^[6-9]\d{9}$", System.Text.RegularExpressions.RegexOptions.Compiled);

    // Basic PAN pattern: 5 letters, 4 digits, 1 letter
    private static readonly System.Text.RegularExpressions.Regex PanRegex =
        new(@"^[A-Z]{5}[0-9]{4}[A-Z]{1}$", System.Text.RegularExpressions.RegexOptions.Compiled);

    public AddGuarantorCommandValidator()
    {
        RuleFor(x => x.ApplicationId)
            .NotEmpty().WithMessage("Application ID is required.");

        RuleFor(x => x.Name)
            .NotEmpty().WithMessage("Guarantor name is required.")
            .MaximumLength(200).WithMessage("Guarantor name cannot exceed 200 characters.");

        RuleFor(x => x.Relationship)
            .NotEmpty().WithMessage("Relationship to applicant is required.")
            .MaximumLength(100).WithMessage("Relationship cannot exceed 100 characters.");

        RuleFor(x => x.PhoneNumber)
            .NotEmpty().WithMessage("Phone number is required.")
            .Matches(PhoneRegex).WithMessage("Phone number must be a valid 10-digit Indian mobile number.");

        RuleFor(x => x.Email)
            .EmailAddress().WithMessage("Email must be a valid email address.")
            .When(x => !string.IsNullOrWhiteSpace(x.Email));

        RuleFor(x => x.PanNumber)
            .Matches(PanRegex).WithMessage("PAN must be in the format AAAAA0000A.")
            .When(x => !string.IsNullOrWhiteSpace(x.PanNumber));

        RuleFor(x => x.MonthlyIncome)
            .GreaterThan(0).WithMessage("Monthly income must be greater than zero.")
            .When(x => x.MonthlyIncome.HasValue);
    }
}
