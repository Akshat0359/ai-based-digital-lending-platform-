using MediatR;
using VelocityCredit.Application.Common;
using VelocityCredit.Contracts.Lending;
using VelocityCredit.Domain.Enums;

namespace VelocityCredit.Application.Lending.Commands.Guarantor;

/// <summary>Adds a guarantor to a Draft loan application. Maximum 2 guarantors per application.</summary>
public record AddGuarantorCommand(
    Guid ApplicationId,
    string Name,
    string Relationship,
    string PhoneNumber,
    string? Email,
    string? PanNumber,
    EmploymentType? EmploymentType,
    decimal? MonthlyIncome,
    Guid? DocumentId
) : IRequest<Result<GuarantorDto>>;
