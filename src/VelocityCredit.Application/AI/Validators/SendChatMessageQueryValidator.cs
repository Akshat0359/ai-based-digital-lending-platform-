using System.Text.RegularExpressions;
using FluentValidation;
using VelocityCredit.Application.AI.Queries.SendChatMessage;

namespace VelocityCredit.Application.AI.Validators;

/// <summary>Validates SendChatMessageQuery inputs.</summary>
public partial class SendChatMessageQueryValidator : AbstractValidator<SendChatMessageQuery>
{
    public SendChatMessageQueryValidator()
    {
        RuleFor(x => x.UserId)
            .NotEmpty().WithMessage("UserId is required.");

        RuleFor(x => x.Message)
            .NotEmpty().WithMessage("Message is required.")
            .MaximumLength(4000).WithMessage("Message cannot exceed 4000 characters.")
            .Must(NotContainAadhaarPattern)
            .WithMessage("Message must not contain Aadhaar-like patterns.");

        RuleFor(x => x.History)
            .Must(h => h is null || h.Count <= 100)
            .WithMessage("Conversation history cannot exceed 100 messages.");
    }

    private static bool NotContainAadhaarPattern(string? message)
    {
        if (string.IsNullOrEmpty(message)) return true;
        return !AadhaarRegex().IsMatch(message);
    }

    [GeneratedRegex(@"[2-9]\d{11}", RegexOptions.None, matchTimeoutMilliseconds: 1000)]
    private static partial Regex AadhaarRegex();
}
