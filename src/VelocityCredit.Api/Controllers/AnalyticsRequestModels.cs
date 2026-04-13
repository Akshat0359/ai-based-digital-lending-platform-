using System.ComponentModel.DataAnnotations;

namespace VelocityCredit.Api.Controllers;

/// <summary>Request to override the auto-categorised category of a transaction record.</summary>
public sealed record OverrideCategoryRequest
{
    [Required]
    [StringLength(100, MinimumLength = 1, ErrorMessage = "Category must be between 1 and 100 characters.")]
    public string Category { get; init; } = string.Empty;

    [StringLength(100, ErrorMessage = "SubCategory must not exceed 100 characters.")]
    public string? SubCategory { get; init; }
}
