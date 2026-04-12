using VelocityCredit.Domain.Entities.Lending;
using VelocityCredit.Domain.Enums;
using VelocityCredit.UnitTests.TestHelpers.Builders;
using FluentAssertions;
using Xunit;

namespace VelocityCredit.UnitTests.Domain.Entities.Lending;

[Trait("Category", "Unit")]
[Trait("Feature", "Lending")]
[Trait("Entity", "Loan")]
public class LoanTests
{
    // ── Loan.Create factory ───────────────────────────────────────────────────

    [Fact]
    public void Create_WhenApplicationApproved_CreatesLoanWithCorrectTerms()
    {
        var product = new LoanProductBuilder()
            .WithInterestRate(12m)
            .WithProcessingFee(2m)
            .Build();

        var application = new LoanApplicationBuilder()
            .BuildApproved();
        application.ApprovedAmount = 100_000m;
        application.ApprovedTenureMonths = 12;

        var loan = Loan.Create(application, product, "VCL-20260412-00001");

        loan.LoanNumber.Should().Be("VCL-20260412-00001");
        loan.PrincipalAmount.Should().Be(100_000m);
        loan.InterestRatePerAnnum.Should().Be(12m);
        loan.TenureMonths.Should().Be(12);
        loan.ProcessingFee.Should().Be(2_000m);           // 2% of 100,000
        loan.DisbursedAmount.Should().Be(98_000m);        // 100,000 - 2,000
        loan.Status.Should().Be(LoanStatus.PendingDisbursement);
        loan.OutstandingPrincipal.Should().Be(100_000m);
    }

    [Fact]
    public void Create_WhenApplicationNotApproved_ThrowsInvalidOperation()
    {
        var product = new LoanProductBuilder().Build();
        var application = new LoanApplicationBuilder()
            .WithStatus(ApplicationStatus.Submitted)
            .Build();

        var act = () => Loan.Create(application, product, "VCL-001");
        act.Should().Throw<InvalidOperationException>()
            .WithMessage("*Approved*");
    }

    [Fact]
    public void Create_WhenApplicationIsNull_ThrowsArgumentNull()
    {
        var product = new LoanProductBuilder().Build();
        var act = () => Loan.Create(null!, product, "VCL-001");
        act.Should().Throw<ArgumentNullException>();
    }

    [Fact]
    public void Create_WhenProductIsNull_ThrowsArgumentNull()
    {
        var application = new LoanApplicationBuilder().BuildApproved();
        var act = () => Loan.Create(application, null!, "VCL-001");
        act.Should().Throw<ArgumentNullException>();
    }

    [Fact]
    public void Create_WhenApprovedAmountIsNull_UsesRequestedAmount()
    {
        var product = new LoanProductBuilder().Build();
        var application = new LoanApplicationBuilder()
            .WithRequestedAmount(75_000m)
            .BuildApproved();
        application.ApprovedAmount = null;  // null → use requested

        var loan = Loan.Create(application, product, "VCL-001");

        loan.PrincipalAmount.Should().Be(75_000m);
    }

    // ── GenerateEmiSchedule ───────────────────────────────────────────────────

    [Fact]
    public void GenerateEmiSchedule_ProducesCorrectCount()
    {
        var product = new LoanProductBuilder()
            .WithInterestRate(12m)
            .WithProcessingFee(2m)
            .Build();

        var application = new LoanApplicationBuilder().BuildApproved();
        application.ApprovedAmount = 100_000m;
        application.ApprovedTenureMonths = 12;

        var loan = Loan.Create(application, product, "VCL-001");
        var emis = loan.GenerateEmiSchedule();

        emis.Should().HaveCount(12);
    }

    [Fact]
    public void GenerateEmiSchedule_InstallmentNumbersAreSequential()
    {
        var product = new LoanProductBuilder().WithInterestRate(12m).Build();
        var application = new LoanApplicationBuilder().BuildApproved();
        application.ApprovedAmount = 60_000m;
        application.ApprovedTenureMonths = 6;

        var loan = Loan.Create(application, product, "VCL-001");
        var emis = loan.GenerateEmiSchedule();

        emis.Select(e => e.InstallmentNumber)
            .Should().BeEquivalentTo([1, 2, 3, 4, 5, 6]);
    }

    [Fact]
    public void GenerateEmiSchedule_LastEmiZerosOutRemainingBalance()
    {
        var product = new LoanProductBuilder().WithInterestRate(12m).Build();
        var application = new LoanApplicationBuilder().BuildApproved();
        application.ApprovedAmount = 100_000m;
        application.ApprovedTenureMonths = 12;

        var loan = Loan.Create(application, product, "VCL-001");
        var emis = loan.GenerateEmiSchedule();

        emis.Last().RemainingBalance.Should().Be(0m,
            "last EMI should zero out the outstanding principal");
    }

    [Fact]
    public void GenerateEmiSchedule_AllEmisHaveUpcomingStatus()
    {
        var product = new LoanProductBuilder().WithInterestRate(12m).Build();
        var application = new LoanApplicationBuilder().BuildApproved();
        application.ApprovedAmount = 50_000m;
        application.ApprovedTenureMonths = 6;

        var loan = Loan.Create(application, product, "VCL-001");
        var emis = loan.GenerateEmiSchedule();

        emis.Should().AllSatisfy(e => e.Status.Should().Be(EmiStatus.Upcoming));
    }

    [Fact]
    public void GenerateEmiSchedule_DueDatesAreMonthlyIncreasing()
    {
        var product = new LoanProductBuilder().WithInterestRate(12m).Build();
        var application = new LoanApplicationBuilder().BuildApproved();
        application.ApprovedAmount = 60_000m;
        application.ApprovedTenureMonths = 3;

        var loan = Loan.Create(application, product, "VCL-001");
        var emis = loan.GenerateEmiSchedule();

        for (int i = 1; i < emis.Count; i++)
        {
            emis[i].DueDate.Should().BeAfter(emis[i - 1].DueDate,
                $"EMI #{i + 1} should be due after EMI #{i}");
        }
    }

    [Fact]
    public void GenerateEmiSchedule_WhenAlreadyDisbursed_ThrowsInvalidOperation()
    {
        var product = new LoanProductBuilder().WithInterestRate(12m).Build();
        var application = new LoanApplicationBuilder().BuildApproved();
        application.ApprovedAmount = 50_000m;
        application.ApprovedTenureMonths = 6;

        var loan = Loan.Create(application, product, "VCL-001");
        loan.DisbursedAt = DateTime.UtcNow;   // simulate already disbursed

        var act = () => loan.GenerateEmiSchedule();
        act.Should().Throw<InvalidOperationException>()
            .WithMessage("*disbursement*");
    }

    // ── MarkDisbursed ─────────────────────────────────────────────────────────

    [Fact]
    public void MarkDisbursed_WhenPendingDisbursement_TransitionsToActive()
    {
        var product = new LoanProductBuilder().Build();
        var application = new LoanApplicationBuilder().BuildApproved();
        var loan = Loan.Create(application, product, "VCL-001");

        loan.MarkDisbursed("TXN-001", DateTime.UtcNow);

        loan.Status.Should().Be(LoanStatus.Active);
        loan.DisbursedAt.Should().NotBeNull();
        loan.DisbursementTransactionId.Should().Be("TXN-001");
    }

    [Fact]
    public void MarkDisbursed_WhenAlreadyActive_ThrowsInvalidOperation()
    {
        var product = new LoanProductBuilder().Build();
        var application = new LoanApplicationBuilder().BuildApproved();
        var loan = Loan.Create(application, product, "VCL-001");
        loan.MarkDisbursed("TXN-001", DateTime.UtcNow);

        var act = () => loan.MarkDisbursed("TXN-002", DateTime.UtcNow);
        act.Should().Throw<InvalidOperationException>();
    }

    // ── UpdateOutstandingAfterPayment ─────────────────────────────────────────

    [Fact]
    public void UpdateOutstandingAfterPayment_ReducesOutstandingAmounts()
    {
        var product = new LoanProductBuilder().WithInterestRate(12m).Build();
        var application = new LoanApplicationBuilder().BuildApproved();
        application.ApprovedAmount = 60_000m;
        application.ApprovedTenureMonths = 6;

        var loan = Loan.Create(application, product, "VCL-001");
        var initialOutstanding = loan.OutstandingPrincipal;

        loan.UpdateOutstandingAfterPayment(5_000m, 600m);

        loan.OutstandingPrincipal.Should().Be(initialOutstanding - 5_000m);
        loan.PaidEmiCount.Should().Be(1);
    }

    [Fact]
    public void UpdateOutstandingAfterPayment_WhenPrincipalZeroed_ClosesLoan()
    {
        var product = new LoanProductBuilder().WithInterestRate(0m).Build();
        var application = new LoanApplicationBuilder().BuildApproved();
        application.ApprovedAmount = 10_000m;
        application.ApprovedTenureMonths = 1;

        var loan = Loan.Create(application, product, "VCL-001");
        loan.MarkDisbursed("TXN-001", DateTime.UtcNow);

        loan.UpdateOutstandingAfterPayment(10_000m, 0m);

        loan.Status.Should().Be(LoanStatus.Closed);
        loan.ClosureType.Should().Be(LoanClosureType.FullPayment);
        loan.ClosedAt.Should().NotBeNull();
    }

    // ── State machine guards ──────────────────────────────────────────────────

    [Fact]
    public void ClassifyAsNpa_WhenActive_TransitionsToDefaultedNpa()
    {
        var product = new LoanProductBuilder().Build();
        var application = new LoanApplicationBuilder().BuildApproved();
        var loan = Loan.Create(application, product, "VCL-001");
        loan.MarkDisbursed("TXN-001", DateTime.UtcNow);

        loan.ClassifyAsNpa();

        loan.Status.Should().Be(LoanStatus.DefaultedNPA);
        loan.NpaClassifiedAt.Should().NotBeNull();
    }

    [Fact]
    public void ClassifyAsNpa_WhenClosed_ThrowsInvalidOperation()
    {
        var product = new LoanProductBuilder().Build();
        var application = new LoanApplicationBuilder().BuildApproved();
        var loan = Loan.Create(application, product, "VCL-001");
        loan.Status = LoanStatus.Closed;  // force closed state

        var act = () => loan.ClassifyAsNpa();
        act.Should().Throw<InvalidOperationException>();
    }
}
