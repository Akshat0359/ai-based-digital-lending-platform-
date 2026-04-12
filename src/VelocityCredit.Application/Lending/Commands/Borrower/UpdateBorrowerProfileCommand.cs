using MediatR;
using VelocityCredit.Application.Common;
using VelocityCredit.Contracts.Lending;
using VelocityCredit.Domain.Enums;

namespace VelocityCredit.Application.Lending.Commands.Borrower;

/// <summary>Updates a borrower's non-identity fields. Resets KYC if key fields change.</summary>
public record UpdateBorrowerProfileCommand(
    string FirstName,
    string LastName,
    DateOnly DateOfBirth,
    Gender Gender,
    string PhoneNumber,
    string Email,
    string AddressLine1,
    string? AddressLine2,
    string City,
    string State,
    string PinCode,
    EmploymentType EmploymentType,
    string? EmployerName,
    decimal MonthlyIncome,
    decimal ExistingEmiAmount,
    byte[] RowVersion
) : IRequest<Result<BorrowerProfileDto>>;
