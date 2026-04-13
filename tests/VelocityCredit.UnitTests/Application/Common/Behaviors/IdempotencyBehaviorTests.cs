using FluentAssertions;
using MediatR;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using VelocityCredit.Application.Abstractions.Repositories.Payments;
using VelocityCredit.Application.Common.Behaviors;
using VelocityCredit.Domain.Entities.Payments;
using VelocityCredit.Domain.Enums;
using Xunit;

namespace VelocityCredit.UnitTests.Application.Common.Behaviors;

[Trait("Category", "Unit")]
[Trait("Feature", "Behaviors")]
public class IdempotencyBehaviorTests
{
    private readonly Mock<IPaymentRepository> _paymentRepoMock = new();

    // ── Non-idempotent command passthrough ─────────────────────────────────────

    [Fact]
    public async Task Handle_NonIdempotentCommand_PassesThrough()
    {
        var behavior = new IdempotencyBehavior<TestNonIdempotentCommand, string>(
            _paymentRepoMock.Object,
            NullLogger<IdempotencyBehavior<TestNonIdempotentCommand, string>>.Instance);

        var result = await behavior.Handle(
            new TestNonIdempotentCommand(),
            (ct) => Task.FromResult("ok"),
            CancellationToken.None);

        result.Should().Be("ok");
        _paymentRepoMock.Verify(
            r => r.GetByReceiptAsync(It.IsAny<string>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    // ── Idempotent command — no existing payment ──────────────────────────────

    [Fact]
    public async Task Handle_IdempotentCommand_NoPriorPayment_ExecutesHandler()
    {
        _paymentRepoMock
            .Setup(r => r.GetByReceiptAsync("test-key", It.IsAny<CancellationToken>()))
            .ReturnsAsync((Payment?)null);

        var behavior = new IdempotencyBehavior<TestIdempotentCommand, string>(
            _paymentRepoMock.Object,
            NullLogger<IdempotencyBehavior<TestIdempotentCommand, string>>.Instance);

        var result = await behavior.Handle(
            new TestIdempotentCommand("test-key"),
            (ct) => Task.FromResult("executed"),
            CancellationToken.None);

        result.Should().Be("executed");
    }

    // ── Idempotent command — existing captured payment ────────────────────────

    [Fact]
    public async Task Handle_IdempotentCommand_ExistingCapturedPayment_SkipsHandler()
    {
        var existingPayment = CreatePaymentWithStatus(PaymentStatus.Captured);
        _paymentRepoMock
            .Setup(r => r.GetByReceiptAsync("test-key", It.IsAny<CancellationToken>()))
            .ReturnsAsync(existingPayment);

        var behavior = new IdempotencyBehavior<TestIdempotentCommand, string>(
            _paymentRepoMock.Object,
            NullLogger<IdempotencyBehavior<TestIdempotentCommand, string>>.Instance);

        var handlerCalled = false;
        var result = await behavior.Handle(
            new TestIdempotentCommand("test-key"),
            (ct) => { handlerCalled = true; return Task.FromResult("should-not-execute"); },
            CancellationToken.None);

        handlerCalled.Should().BeFalse();
        result.Should().BeNull(); // default! for string
    }

    // ── Idempotent command — existing non-captured payment ────────────────────

    [Fact]
    public async Task Handle_IdempotentCommand_ExistingInitiatedPayment_ExecutesHandler()
    {
        var existingPayment = CreatePaymentWithStatus(PaymentStatus.Initiated);
        _paymentRepoMock
            .Setup(r => r.GetByReceiptAsync("test-key", It.IsAny<CancellationToken>()))
            .ReturnsAsync(existingPayment);

        var behavior = new IdempotencyBehavior<TestIdempotentCommand, string>(
            _paymentRepoMock.Object,
            NullLogger<IdempotencyBehavior<TestIdempotentCommand, string>>.Instance);

        var result = await behavior.Handle(
            new TestIdempotentCommand("test-key"),
            (ct) => Task.FromResult("executed"),
            CancellationToken.None);

        result.Should().Be("executed");
    }

    // ── Helpers ───────────────────────────────────────────────────────────────

    private static Payment CreatePaymentWithStatus(PaymentStatus status)
    {
        var payment = new Payment
        {
            Id = Guid.NewGuid(),
            LoanId = Guid.NewGuid(),
            BorrowerId = Guid.NewGuid(),
            EmiId = Guid.NewGuid(),
            Amount = 5000m,
            PaymentType = PaymentType.EmiPayment,
            Receipt = "test-key",
            RazorpayOrderId = "order_123",
            Status = status,
            InitiatedAt = DateTime.UtcNow
        };

        return payment;
    }

    // ── Test command types ────────────────────────────────────────────────────

    private record TestNonIdempotentCommand : IRequest<string>;

    private record TestIdempotentCommand(string IdempotencyKey) : IRequest<string>, IIdempotentCommand;
}
