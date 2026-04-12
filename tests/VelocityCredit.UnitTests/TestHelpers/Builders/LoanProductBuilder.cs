using VelocityCredit.Domain.Entities.Lending;
using VelocityCredit.Domain.Enums;

namespace VelocityCredit.UnitTests.TestHelpers.Builders;

/// <summary>
/// Fluent builder for <see cref="LoanProduct"/> test data with sensible defaults.
/// Defaults match the PERSONAL loan product seed data.
/// </summary>
public class LoanProductBuilder
{
    private Guid _id = Guid.NewGuid();
    private string _name = "Personal Loan";
    private string _code = "PERSONAL";
    private LoanProductType _type = LoanProductType.Personal;
    private string _description = "Test personal loan product";
    private decimal _interestRate = 12.00m;
    private decimal _processingFee = 2.00m;
    private decimal _minAmount = 10_000m;
    private decimal _maxAmount = 500_000m;
    private int _minTenure = 3;
    private int _maxTenure = 60;
    private int? _minCibil = 650;
    private decimal? _minMonthlyIncome = 25_000m;
    private decimal? _maxDti = 0.50m;
    private int _minAge = 18;
    private int _maxAge = 65;
    private string _eligibility = "Min CIBIL 650";
    private string _requiredDocs = "[0,1,2,3,4,5]";
    private decimal _prepaymentPenalty = 0m;
    private decimal _latePenalty = 2.00m;
    private int _gracePeriod = 0;
    private bool _isActive = true;
    private byte[] _rowVersion = [1, 2, 3, 4, 5, 6, 7, 8];

    public LoanProductBuilder WithId(Guid id) { _id = id; return this; }
    public LoanProductBuilder WithCode(string code) { _code = code; return this; }
    public LoanProductBuilder WithType(LoanProductType type) { _type = type; return this; }
    public LoanProductBuilder WithInterestRate(decimal rate) { _interestRate = rate; return this; }
    public LoanProductBuilder WithProcessingFee(decimal fee) { _processingFee = fee; return this; }
    public LoanProductBuilder WithAmountRange(decimal min, decimal max) { _minAmount = min; _maxAmount = max; return this; }
    public LoanProductBuilder WithTenureRange(int min, int max) { _minTenure = min; _maxTenure = max; return this; }
    public LoanProductBuilder WithMinCibil(int? score) { _minCibil = score; return this; }
    public LoanProductBuilder WithMinMonthlyIncome(decimal? income) { _minMonthlyIncome = income; return this; }
    public LoanProductBuilder WithMaxDti(decimal? dti) { _maxDti = dti; return this; }
    public LoanProductBuilder WithAgeRange(int min, int max) { _minAge = min; _maxAge = max; return this; }
    public LoanProductBuilder WithLatePenalty(decimal rate) { _latePenalty = rate; return this; }
    public LoanProductBuilder WithGracePeriod(int days) { _gracePeriod = days; return this; }
    public LoanProductBuilder AsInactive() { _isActive = false; return this; }
    public LoanProductBuilder WithRequiredDocs(string json) { _requiredDocs = json; return this; }
    public LoanProductBuilder WithRowVersion(byte[] rv) { _rowVersion = rv; return this; }

    public LoanProduct Build() => new()
    {
        Id = _id,
        Name = _name,
        Code = _code,
        Type = _type,
        Description = _description,
        InterestRatePerAnnum = _interestRate,
        ProcessingFeePercent = _processingFee,
        MinAmount = _minAmount,
        MaxAmount = _maxAmount,
        MinTenureMonths = _minTenure,
        MaxTenureMonths = _maxTenure,
        MinCibilScore = _minCibil,
        MinMonthlyIncome = _minMonthlyIncome,
        MaxDebtToIncomeRatio = _maxDti,
        MinAgeYears = _minAge,
        MaxAgeYears = _maxAge,
        EligibilityCriteria = _eligibility,
        RequiredDocumentTypes = _requiredDocs,
        PrepaymentPenaltyPercent = _prepaymentPenalty,
        LatePenaltyRatePerAnnum = _latePenalty,
        GracePeriodDays = _gracePeriod,
        IsActive = _isActive,
        RowVersion = _rowVersion,
        CreatedAtUtc = DateTime.UtcNow
    };
}
