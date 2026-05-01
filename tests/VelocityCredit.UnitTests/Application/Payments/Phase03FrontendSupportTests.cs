using FluentAssertions;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using VelocityCredit.Application.Abstractions;
using VelocityCredit.Application.Abstractions.Repositories.Payments;
using VelocityCredit.Application.Payments.Handlers;
using VelocityCredit.Application.Payments.Queries;
using VelocityCredit.Domain.Entities.Payments;
using VelocityCredit.Domain.Enums;
using Xunit;

namespace VelocityCredit.UnitTests.Application.Payments;

/// <summary>
/// Tests for Phase 03 §22.4 / §23.7 — the <c>Source</c> field added to
/// <c>DisbursementTransferDto</c> must round-trip through the
/// <see cref="GetDisbursementStatusQueryHandler"/> mapping so the borrower
/// disbursement page and admin disbursement detail can render the
/// "Webhook vs Polling" indicator.
/// </summary>
public sealed class Phase03FrontendSupportTests
{
    private readonly Mock<IUnitOfWork> _uow = new();
    private readonly Mock<IDisbursementTransferRepository> _transfers = new();
    private readonly Mock<ICurrentUser> _user = new();
    private readonly Guid _userId = Guid.NewGuid();
    private readonly Guid _loanId = Guid.NewGuid();

    public Phase03FrontendSupportTests()
    {
        _uow.SetupGet(u => u.DisbursementTransfers).Returns(_transfers.Object);
        _user.SetupGet(c => c.UserId).Returns(_userId.ToString());
    }

    private GetDisbursementStatusQueryHandler CreateSut() =>
        new(_uow.Object, _user.Object,
            NullLogger<GetDisbursementStatusQueryHandler>.Instance);

    private static DisbursementTransfer CreateTransfer(DisbursementSource source) => new()
    {
        Id = Guid.NewGuid(),
        LoanId = Guid.NewGuid(),
        BorrowerId = Guid.NewGuid(),
        Amount = 100_000m,
        Status = DisbursementStatus.Completed,
        BeneficiaryName = "Acme",
        BeneficiaryAccountNumber = "012345678901",
        BeneficiaryIfsc = "HDFC0000001",
        InitiatedAt = DateTime.UtcNow,
        InitiatedBy = "admin",
        Source = source,
    };

    [Fact]
    public async Task GetDisbursementStatus_propagates_Webhook_source()
    {
        _transfers.Setup(r => r.GetByLoanIdAsync(_loanId, It.IsAny<CancellationToken>()))
                  .ReturnsAsync(CreateTransfer(DisbursementSource.Webhook));

        var result = await CreateSut().Handle(new GetDisbursementStatusQuery(_loanId), default);

        result.IsSuccess.Should().BeTrue();
        result.Value!.Source.Should().Be(DisbursementSource.Webhook);
    }

    [Fact]
    public async Task GetDisbursementStatus_propagates_Polling_source()
    {
        _transfers.Setup(r => r.GetByLoanIdAsync(_loanId, It.IsAny<CancellationToken>()))
                  .ReturnsAsync(CreateTransfer(DisbursementSource.Polling));

        var result = await CreateSut().Handle(new GetDisbursementStatusQuery(_loanId), default);

        result.IsSuccess.Should().BeTrue();
        result.Value!.Source.Should().Be(DisbursementSource.Polling);
    }

    [Fact]
    public async Task GetDisbursementStatus_returns_failure_when_no_transfer()
    {
        _transfers.Setup(r => r.GetByLoanIdAsync(_loanId, It.IsAny<CancellationToken>()))
                  .ReturnsAsync((DisbursementTransfer?)null);

        var result = await CreateSut().Handle(new GetDisbursementStatusQuery(_loanId), default);

        result.IsSuccess.Should().BeFalse();
        result.Error.Should().Contain("not found");
    }
}
