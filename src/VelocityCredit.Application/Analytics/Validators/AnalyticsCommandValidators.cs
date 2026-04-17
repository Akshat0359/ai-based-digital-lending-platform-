using FluentValidation;
using VelocityCredit.Application.Analytics;
using VelocityCredit.Application.Analytics.Commands;

namespace VelocityCredit.Application.Analytics.Validators;

/// <summary>Validates <see cref="UploadTransactionLogCommand"/>.</summary>
public class UploadTransactionLogCommandValidator : AbstractValidator<UploadTransactionLogCommand>
{
    private static readonly string[] AllowedExtensions = [".csv"];
    private const long MaxFileSizeBytes = 10 * 1024 * 1024; // 10 MB

    public UploadTransactionLogCommandValidator()
    {
        RuleFor(x => x.FileName)
            .NotEmpty().WithMessage("File name is required");

        RuleFor(x => x.FileSizeBytes)
            .GreaterThan(0).WithMessage("File is required")
            .LessThanOrEqualTo(MaxFileSizeBytes).WithMessage("File size must not exceed 10 MB");

        RuleFor(x => x.FileName)
            .Must(BeAllowedExtension)
            .WithMessage("Unsupported file format. Allowed: CSV");
    }

    private static bool BeAllowedExtension(string fileName)
    {
        if (string.IsNullOrWhiteSpace(fileName)) return false;
        var ext = Path.GetExtension(fileName).ToLowerInvariant();
        return AllowedExtensions.Contains(ext);
    }
}

/// <summary>Validates <see cref="OverrideCategoryCommand"/>.</summary>
public class OverrideCategoryCommandValidator : AbstractValidator<OverrideCategoryCommand>
{
    private static readonly HashSet<string> KnownCategories =
        new(TransactionCategoryTaxonomy.All, StringComparer.OrdinalIgnoreCase);

    public OverrideCategoryCommandValidator()
    {
        RuleFor(x => x.TransactionRecordId).NotEmpty().WithMessage("Transaction record ID is required");

        RuleFor(x => x.NewCategory)
            .NotEmpty().WithMessage("Category is required")
            .MaximumLength(50).WithMessage("Category cannot exceed 50 characters")
            .Must(BeKnownCategory).WithMessage(x => $"Unknown category: '{x.NewCategory}'");
    }

    private static bool BeKnownCategory(string category) =>
        !string.IsNullOrWhiteSpace(category) && KnownCategories.Contains(category);
}
