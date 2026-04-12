using VelocityCredit.Domain.Entities.Lending;
using VelocityCredit.Domain.Enums;

namespace VelocityCredit.UnitTests.TestHelpers.Builders;

/// <summary>
/// Fluent builder for <see cref="Borrower"/> test data with sensible defaults.
/// </summary>
/// <example>
/// <code>
/// var borrower = new BorrowerBuilder()
///     .WithKycStatus(KycStatus.Verified)
///     .WithMonthlyIncome(50_000m)
///     .Build();
/// </code>
/// </example>
public class BorrowerBuilder
{
    private Guid _id = Guid.NewGuid();
    private Guid _userId = Guid.NewGuid();
    private string _firstName = "Ravi";
    private string _lastName = "Kumar";
    private DateOnly _dateOfBirth = new(1990, 6, 15);
    private Gender _gender = Gender.Male;
    private string _panNumber = "ABCPK1234E";
    private string _aadhaarHash = "sha256hashvalue";
    private string _aadhaarLast4 = "5678";
    private string _phoneNumber = "9876543210";
    private string _email = "ravi.kumar@example.com";
    private string _addressLine1 = "123 MG Road";
    private string? _addressLine2 = null;
    private string _city = "Bengaluru";
    private string _state = "Karnataka";
    private string _pinCode = "560001";
    private EmploymentType _employmentType = EmploymentType.Salaried;
    private string? _employerName = "Acme Corp";
    private decimal _monthlyIncome = 60_000m;
    private decimal _existingEmiAmount = 5_000m;
    private int? _cibilScore = 720;
    private KycStatus _kycStatus = KycStatus.Pending;
    private byte[] _rowVersion = [1, 2, 3, 4, 5, 6, 7, 8];

    public BorrowerBuilder WithId(Guid id) { _id = id; return this; }
    public BorrowerBuilder WithUserId(Guid userId) { _userId = userId; return this; }
    public BorrowerBuilder WithName(string firstName, string lastName) { _firstName = firstName; _lastName = lastName; return this; }
    public BorrowerBuilder WithDateOfBirth(DateOnly dob) { _dateOfBirth = dob; return this; }
    public BorrowerBuilder WithPanNumber(string pan) { _panNumber = pan; return this; }
    public BorrowerBuilder WithMonthlyIncome(decimal income) { _monthlyIncome = income; return this; }
    public BorrowerBuilder WithExistingEmi(decimal emi) { _existingEmiAmount = emi; return this; }
    public BorrowerBuilder WithCibilScore(int? score) { _cibilScore = score; return this; }
    public BorrowerBuilder WithKycStatus(KycStatus status) { _kycStatus = status; return this; }
    public BorrowerBuilder WithEmploymentType(EmploymentType type) { _employmentType = type; return this; }
    public BorrowerBuilder WithRowVersion(byte[] rv) { _rowVersion = rv; return this; }

    public Borrower Build() => new()
    {
        Id = _id,
        UserId = _userId,
        FirstName = _firstName,
        LastName = _lastName,
        DateOfBirth = _dateOfBirth,
        Gender = _gender,
        PanNumber = _panNumber,
        AadhaarNumberHash = _aadhaarHash,
        AadhaarLastFourDigits = _aadhaarLast4,
        PhoneNumber = _phoneNumber,
        Email = _email,
        AddressLine1 = _addressLine1,
        AddressLine2 = _addressLine2,
        City = _city,
        State = _state,
        PinCode = _pinCode,
        EmploymentType = _employmentType,
        EmployerName = _employerName,
        MonthlyIncome = _monthlyIncome,
        ExistingEmiAmount = _existingEmiAmount,
        CibilScore = _cibilScore,
        KycStatus = _kycStatus,
        RowVersion = _rowVersion,
        CreatedAtUtc = DateTime.UtcNow
    };
}
