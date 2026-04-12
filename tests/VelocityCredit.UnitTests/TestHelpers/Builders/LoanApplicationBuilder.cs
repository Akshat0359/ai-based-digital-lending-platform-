using VelocityCredit.Domain.Entities.Lending;
using VelocityCredit.Domain.Enums;

namespace VelocityCredit.UnitTests.TestHelpers.Builders;

/// <summary>
/// Fluent builder for <see cref="LoanApplication"/> test data.
/// </summary>
public class LoanApplicationBuilder
{
    private Guid _id = Guid.NewGuid();
    private string _applicationNumber = "VC-20260412-00001";
    private Guid _borrowerId = Guid.NewGuid();
    private Guid _loanProductId = Guid.NewGuid();
    private decimal _requestedAmount = 100_000m;
    private int _requestedTenure = 24;
    private string _purpose = "Home renovation";
    private ApplicationStatus _status = ApplicationStatus.Draft;
    private int _currentStep = 1;
    private byte[] _rowVersion = [1, 2, 3, 4, 5, 6, 7, 8];

    public LoanApplicationBuilder WithId(Guid id) { _id = id; return this; }
    public LoanApplicationBuilder WithApplicationNumber(string num) { _applicationNumber = num; return this; }
    public LoanApplicationBuilder WithBorrowerId(Guid id) { _borrowerId = id; return this; }
    public LoanApplicationBuilder WithLoanProductId(Guid id) { _loanProductId = id; return this; }
    public LoanApplicationBuilder WithRequestedAmount(decimal amount) { _requestedAmount = amount; return this; }
    public LoanApplicationBuilder WithTenure(int months) { _requestedTenure = months; return this; }
    public LoanApplicationBuilder WithStatus(ApplicationStatus status) { _status = status; return this; }
    public LoanApplicationBuilder WithStep(int step) { _currentStep = step; return this; }
    public LoanApplicationBuilder WithRowVersion(byte[] rv) { _rowVersion = rv; return this; }

    public LoanApplication Build() => new()
    {
        Id = _id,
        ApplicationNumber = _applicationNumber,
        BorrowerId = _borrowerId,
        LoanProductId = _loanProductId,
        RequestedAmount = _requestedAmount,
        RequestedTenureMonths = _requestedTenure,
        Purpose = _purpose,
        Status = _status,
        CurrentStep = _currentStep,
        RowVersion = _rowVersion,
        CreatedAtUtc = DateTime.UtcNow
    };

    /// <summary>Builds a submitted application (Status = Submitted, SubmittedAt set).</summary>
    public LoanApplication BuildSubmitted()
    {
        var app = Build();
        app.Status = ApplicationStatus.Submitted;
        app.SubmittedAt = DateTime.UtcNow;
        return app;
    }

    /// <summary>Builds an approved application with ExpiresAt 30 days from now.</summary>
    public LoanApplication BuildApproved(string adminUserId = "admin-user-id")
    {
        var app = BuildSubmitted();
        app.Status = ApplicationStatus.UnderReview;
        app.ReviewedBy = adminUserId;
        app.ReviewedAt = DateTime.UtcNow;
        app.Status = ApplicationStatus.Approved;
        app.ApprovedAmount = _requestedAmount;
        app.ApprovedTenureMonths = _requestedTenure;
        app.ExpiresAt = DateTime.UtcNow.AddDays(30);
        return app;
    }
}
