using MediatR;
using VelocityCredit.Application.Common;
using VelocityCredit.Contracts.Lending;
using VelocityCredit.Domain.Enums;

namespace VelocityCredit.Application.Lending.Commands.Borrower;

/// <summary>Creates a new borrower profile for the currently authenticated user.</summary>
public record CreateBorrowerProfileCommand(
    string FirstName,
    string LastName,
    DateOnly DateOfBirth,
    Gender Gender,
    string PanNumber,
    /// <summary>Full 12-digit Aadhaar. Hashed in the handler — never persisted in plaintext.</summary>
    string AadhaarNumber,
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
    decimal ExistingEmiAmount
) : IRequest<Result<BorrowerProfileDto>>;
