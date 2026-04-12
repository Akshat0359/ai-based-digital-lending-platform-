using VelocityCredit.Domain.Common;
using VelocityCredit.Domain.Enums;

namespace VelocityCredit.Domain.Entities.Lending;

/// <summary>
/// Represents a loan guarantor attached to a draft application.
/// Guarantors can only be added/removed while the application is in Draft status.
/// </summary>
public class Guarantor : BaseEntity
{
    public Guid LoanApplicationId { get; set; }

    public string Name { get; set; } = string.Empty;
    public string Relationship { get; set; } = string.Empty;
    public string PhoneNumber { get; set; } = string.Empty;
    public string? Email { get; set; }
    public string? PanNumber { get; set; }
    public EmploymentType? EmploymentType { get; set; }
    public decimal? MonthlyIncome { get; set; }

    /// <summary>Optional link to a supporting document uploaded for this guarantor.</summary>
    public Guid? DocumentId { get; set; }

    // Navigation
    public LoanApplication? LoanApplication { get; set; }
    public Document? Document { get; set; }
}
