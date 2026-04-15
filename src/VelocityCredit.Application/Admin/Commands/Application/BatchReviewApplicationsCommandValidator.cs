using FluentValidation;

namespace VelocityCredit.Application.Admin.Commands.Application;

/// <summary>
/// Validates <see cref="BatchReviewApplicationsCommand"/> parameters.
/// </summary>
public sealed class BatchReviewApplicationsCommandValidator
    : AbstractValidator<BatchReviewApplicationsCommand>
{
    private const int MaxBatchSize = 50;

    public BatchReviewApplicationsCommandValidator()
    {
        RuleFor(c => c.Items)
            .NotEmpty()
            .WithMessage("At least one application is required");

        RuleFor(c => c.Items)
            .Must(items => items is null || items.Count <= MaxBatchSize)
            .WithMessage("Batch size must not exceed 50 items");

        RuleFor(c => c.Items)
            .Must(items => items is null
                || items.Count == 0
                || items.Select(i => i.Decision).Distinct().Count() == 1)
            .WithMessage("All items in a batch must have the same decision");

        RuleFor(c => c.Items)
            .Must(items => items is null
                || items.Select(i => i.ApplicationId).Distinct().Count() == items.Count)
            .WithMessage("Duplicate application ID found in batch");

        RuleForEach(c => c.Items)
            .SetValidator(new BatchReviewItemValidator());
    }
}

/// <summary>
/// Validates individual items within a batch review.
/// </summary>
internal sealed class BatchReviewItemValidator : AbstractValidator<BatchReviewItem>
{
    public BatchReviewItemValidator()
    {
        RuleFor(i => i.ApplicationId)
            .NotEmpty()
            .WithMessage("Application ID is required for each item");

        RuleFor(i => i.Reason)
            .NotEmpty()
            .When(i => i.Decision == ApplicationDecision.Reject)
            .WithMessage("Reason is required for reject decisions");

        RuleFor(i => i.Reason)
            .MaximumLength(1000)
            .WithMessage("Reason must not exceed 1000 characters");

        RuleFor(i => i.Notes)
            .MaximumLength(2000)
            .WithMessage("Notes must not exceed 2000 characters");
    }
}
