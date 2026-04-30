using FluentAssertions;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using VelocityCredit.Application.Abstractions.Repositories.Payments;
using VelocityCredit.Application.Admin.Commands.Reconciliation;
using VelocityCredit.Domain.Entities.Payments;
using VelocityCredit.Domain.Enums;
using VelocityCredit.UnitTests.TestHelpers.Fixtures;
using Xunit;

namespace VelocityCredit.UnitTests.Application.Admin.Commands.Reconciliation;

[Trait("Category", "Unit")]
[Trait("Feature", "Reconciliation")]
public class ReconcilePaymentCommandHandlerTests
{
    private static Payment CreatePayment(PaymentStatus status) => new()
    {
        LoanId = Guid.NewGuid(),
        BorrowerId = Guid.NewGuid(),
        PaymentNumber = "VCP-20260412-00001",
        Amount = 10_000m,
        PaymentType = PaymentType.EmiPayment,
        Status = status,
        Receipt = "vc-emi-test-1",
        InitiatedAt = DateTime.UtcNow,
    };

    private static (ReconcilePaymentCommandHandler sut,
                    CommandHandlerTestFixture<ReconcilePaymentCommandHandler> fx,
                    Mock<IPaymentRepository> repo)
        BuildSut(Payment? payment, Guid adminId)
    {
        var fx = new CommandHandlerTestFixture<ReconcilePaymentCommandHandler>()
            .WithAuthenticatedUser(adminId);

        var repo = new Mock<IPaymentRepository>();
        repo.Setup(r => r.GetByIdAsync(It.IsAny<Guid>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(payment);
        repo.Setup(r => r.UpdateAsync(It.IsAny<Payment>(), It.IsAny<byte[]>(), It.IsAny<CancellationToken>()))
            .Returns(Task.CompletedTask);

        fx.MockUnitOfWork.Setup(u => u.Payments).Returns(repo.Object);
        fx.MockUnitOfWork.Setup(u => u.SaveChangesAsync(It.IsAny<CancellationToken>())).ReturnsAsync(1);

        var sut = new ReconcilePaymentCommandHandler(
            fx.MockUnitOfWork.Object,
            fx.MockCurrentUser.Object,
            NullLogger<ReconcilePaymentCommandHandler>.Instance);

        return (sut, fx, repo);
    }

    [Theory]
    [InlineData(PaymentStatus.Captured)]
    [InlineData(PaymentStatus.PartiallyRefunded)]
    [InlineData(PaymentStatus.Refunded)]
    public async Task Handle_AllowsReconciliation_ForPostCaptureStatuses(PaymentStatus status)
    {
        var payment = CreatePayment(status);
        var (sut, _, repo) = BuildSut(payment, Guid.NewGuid());

        var result = await sut.Handle(
            new ReconcilePaymentCommand(Guid.NewGuid(), ReconciliationStatus.Matched, "ok"),
            CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        payment.ReconciliationStatus.Should().Be(ReconciliationStatus.Matched);
        repo.Verify(r => r.UpdateAsync(payment, It.IsAny<byte[]>(), It.IsAny<CancellationToken>()), Times.Once);
    }

    [Theory]
    [InlineData(PaymentStatus.Initiated)]
    [InlineData(PaymentStatus.Processing)]
    [InlineData(PaymentStatus.Failed)]
    public async Task Handle_RejectsReconciliation_ForNonPostCaptureStatuses(PaymentStatus status)
    {
        var payment = CreatePayment(status);
        var (sut, _, _) = BuildSut(payment, Guid.NewGuid());

        var result = await sut.Handle(
            new ReconcilePaymentCommand(Guid.NewGuid(), ReconciliationStatus.Matched, "ok"),
            CancellationToken.None);

        result.IsSuccess.Should().BeFalse();
        result.Error.Should().Contain(status.ToString());
    }
}
