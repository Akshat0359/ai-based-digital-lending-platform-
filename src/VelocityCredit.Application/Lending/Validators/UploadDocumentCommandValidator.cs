using FluentValidation;
using VelocityCredit.Application.Lending.Commands.Document;

namespace VelocityCredit.Application.Lending.Validators;

/// <summary>
/// Validates <see cref="UploadDocumentCommand"/> inputs.
/// Note: magic-byte and size validation are also enforced inside the handler as a defence-in-depth measure.
/// </summary>
public class UploadDocumentCommandValidator : AbstractValidator<UploadDocumentCommand>
{
    private static readonly string[] AllowedContentTypes =
        ["application/pdf", "image/jpeg", "image/png"];

    private const long MaxFileSizeBytes = 5 * 1024 * 1024; // 5 MB

    public UploadDocumentCommandValidator()
    {
        RuleFor(x => x.OwnerId)
            .NotEmpty().WithMessage("Owner ID is required.");

        RuleFor(x => x.FileName)
            .NotEmpty().WithMessage("File name is required.")
            .MaximumLength(255).WithMessage("File name cannot exceed 255 characters.");

        RuleFor(x => x.ContentType)
            .NotEmpty().WithMessage("Content type is required.")
            .Must(ct => AllowedContentTypes.Contains(ct, StringComparer.OrdinalIgnoreCase))
            .WithMessage("Only PDF, JPEG, and PNG files are allowed.");

        RuleFor(x => x.FileSizeBytes)
            .GreaterThan(0).WithMessage("File must not be empty.")
            .LessThanOrEqualTo(MaxFileSizeBytes)
            .WithMessage($"File size cannot exceed {MaxFileSizeBytes / 1024 / 1024} MB.");

        RuleFor(x => x.FileStream)
            .NotNull().WithMessage("File stream is required.");
    }
}
