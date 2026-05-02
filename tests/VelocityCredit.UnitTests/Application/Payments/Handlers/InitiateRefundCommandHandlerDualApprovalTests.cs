using FluentAssertions;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using VelocityCredit.Application.Abstractions;
using VelocityCredit.Application.Abstractions.Repositories.Payments;
using VelocityCredit.Application.Common;
using VelocityCredit.Application.Payments.Commands;
using VelocityCredit.Application.Payments.Handlers;
using VelocityCredit.Domain.Entities.Payments;
using VelocityCredit.Domain.Enums;
using Xunit;

namespace VelocityCredit.UnitTests.Application.Payments.Handlers;

/// <summary>
/// Phase 04 §27.4 — focused tests for the dual-approval (4-eyes) gate on
/// high-value refunds. Other refund-handler behaviour is exercised by the
/// existing integration test in <c>RazorpayRefundsAndDisputesIntegrationTests</c>.
/// </summary>
[Trait("Category", "Unit")]
[Trait("Feature", "Razorpay")]
public class InitiateRefundCommandHandlerDualApprovalTests
{
    private readonly Mock<IUnitOfWork> _uow = new();
    private readonly Mock<IPaymentRepository> _payments = new();
    private readonly Mock<IRefundRepository> _refunds = new();
    private readonly Mock<IRazorpayService> _rzp = new();
    private readonly Mock<IRazorpayOptionsView> _optionsView = new();
    private readonly Mock<ICurrentUser> _user = new();
    private readonly Guid _initiatorId = Guid.NewGuid();

    public InitiateRefundCommandHandlerDualApprovalTests()
    {
        _uow.SetupGet(u => u.Payments).Returns(_payments.Object);
        _uow.SetupGet(u => u.Refunds).Returns(_refunds.Object);
        _user.SetupGet(c => c.UserId).Returns(_initiatorId.ToString());

        _optionsView.SetupGet(v => v.Snapshot).Returns(new RazorpayOptionsSnapshot(
            BaseUrl: "https://api.razorpay.com/v1/",
            WebhookSecret: "wh_secret",
            EnableDisbursementPollingFallback: false,
            AutoFetchSettlements: false,
            WebhookIpAllowListCount: 0,
            DisbursementSafetyBufferRupees: 0m,
            RefundDualApprovalThresholdRupees: 50_000m));
    }

    private InitiateRefundCommandHandler CreateSut() => new(
        _uow.Object, _rzp.Object, _optionsView.Object, _user.Object,
        NullLogger<InitiateRefundCommandHandler>.Instance);

    private Payment SeedCapturedPayment(decimal amount)
    {
        var p = new Payment
        {
            Id = Guid.NewGuid(),
            Amount = amount,
            Status = PaymentStatus.Captured,
            RazorpayPaymentId = "pay_abc",
            Currency = "INR",
        };
        _payments.Setup(r => r.GetByIdAsync(p.Id, It.IsAny<CancellationToken>()))
            .ReturnsAsync(p);
        return p;
    }

    [Fact]
    public async Task Refund_below_threshold_does_not_require_secondary_approver()
    {
        var payment = SeedCapturedPayment(amount: 49_999m);
        var sut = CreateSut();

        // We expect the dual-approval gate to be skipped. The handler will
        // proceed past that gate and call IRazorpayService.CreateRefundAsync.
        // Have the service throw a sentinel so we can confirm we passed the gate
        // without needing to mock the entire repository surface.
        _rzp.Setup(r => r.CreateRefundAsync(
                It.IsAny<string>(), It.IsAny<decimal>(),
                It.IsAny<string>(), It.IsAny<CancellationToken>()))
            .ThrowsAsync(new InvalidOperationException("__GATE_PASSED__"));

        Func<Task> act = () => sut.Handle(
            new InitiateRefundCommand(payment.Id, 49_999m, "duplicate-charge"),
            CancellationToken.None);

        // Either the handler returns Failure (no Razorpay id) or throws our sentinel.
        // Either way it must NOT fail the dual-approval gate.
        try
        {
            var result = await sut.Handle(
                new InitiateRefundCommand(payment.Id, 49_999m, "duplicate-charge"),
                CancellationToken.None);

            // If it returned Failure, ensure it's not the dual-approval message.
            if (result.IsFailure)
            {
                result.Error.Should().NotContain("second approver");
                result.Error.Should().NotContain("4-eyes");
            }
        }
        catch (InvalidOperationException ex) when (ex.Message == "__GATE_PASSED__")
        {
            // Expected — sentinel proves we reached the Razorpay call.
        }
    }

    [Fact]
    public async Task Refund_at_threshold_without_secondary_approver_is_rejected()
    {
        var payment = SeedCapturedPayment(amount: 100_000m);
        var sut = CreateSut();

        var result = await sut.Handle(
            new InitiateRefundCommand(payment.Id, 50_000m, "compliance-recall"),
            CancellationToken.None);

        result.IsFailure.Should().BeTrue();
        result.Error.Should().Contain("second approver");
        // Razorpay must NOT have been called.
        _rzp.Verify(r => r.CreateRefundAsync(
            It.IsAny<string>(), It.IsAny<decimal>(),
            It.IsAny<string>(), It.IsAny<CancellationToken>()),
            Times.Never());
    }

    [Fact]
    public async Task Refund_above_threshold_without_secondary_approver_is_rejected()
    {
        var payment = SeedCapturedPayment(amount: 100_000m);
        var sut = CreateSut();

        var result = await sut.Handle(
            new InitiateRefundCommand(payment.Id, 75_000m, "compliance-recall"),
            CancellationToken.None);

        result.IsFailure.Should().BeTrue();
        result.Error.Should().Contain("second approver");
    }

    [Fact]
    public async Task Refund_above_threshold_with_same_initiator_as_approver_is_rejected()
    {
        var payment = SeedCapturedPayment(amount: 100_000m);
        var sut = CreateSut();

        var result = await sut.Handle(
            new InitiateRefundCommand(payment.Id, 75_000m, "compliance-recall",
                SecondaryApproverId: _initiatorId),
            CancellationToken.None);

        result.IsFailure.Should().BeTrue();
        result.Error.Should().Contain("different");
        result.Error.Should().Contain("4-eyes");
    }

    [Fact]
    public async Task Refund_above_threshold_with_empty_guid_approver_is_rejected()
    {
        var payment = SeedCapturedPayment(amount: 100_000m);
        var sut = CreateSut();

        var result = await sut.Handle(
            new InitiateRefundCommand(payment.Id, 75_000m, "compliance-recall",
                SecondaryApproverId: Guid.Empty),
            CancellationToken.None);

        result.IsFailure.Should().BeTrue();
        result.Error.Should().Contain("second approver");
    }

    [Fact]
    public async Task Threshold_of_zero_disables_dual_approval_requirement()
    {
        // Operator override: threshold 0 means "never require 4-eyes" per the
        // validator's permitted range.
        _optionsView.SetupGet(v => v.Snapshot).Returns(new RazorpayOptionsSnapshot(
            BaseUrl: "https://api.razorpay.com/v1/",
            WebhookSecret: "wh_secret",
            EnableDisbursementPollingFallback: false,
            AutoFetchSettlements: false,
            WebhookIpAllowListCount: 0,
            DisbursementSafetyBufferRupees: 0m,
            RefundDualApprovalThresholdRupees: 0m));

        var payment = SeedCapturedPayment(amount: 100_000m);
        var sut = CreateSut();

        // Make Razorpay throw a sentinel so we know the gate was passed.
        _rzp.Setup(r => r.CreateRefundAsync(
                It.IsAny<string>(), It.IsAny<decimal>(),
                It.IsAny<string>(), It.IsAny<CancellationToken>()))
            .ThrowsAsync(new InvalidOperationException("__GATE_PASSED__"));

        try
        {
            var result = await sut.Handle(
                new InitiateRefundCommand(payment.Id, 100_000m, "test"),
                CancellationToken.None);
            if (result.IsFailure)
            {
                result.Error.Should().NotContain("second approver");
            }
        }
        catch (InvalidOperationException ex) when (ex.Message == "__GATE_PASSED__")
        {
            // Pass — gate was skipped because threshold == 0.
        }
    }

    [Fact]
    public async Task Refund_for_non_captured_payment_is_rejected_before_dual_approval_check()
    {
        // Defence-in-depth: a high-value refund against an Authorized payment
        // should fail with the status error, not with "second approver missing".
        var payment = new Payment
        {
            Id = Guid.NewGuid(),
            Amount = 100_000m,
            Status = PaymentStatus.Processing,
            RazorpayPaymentId = "pay_abc",
        };
        _payments.Setup(r => r.GetByIdAsync(payment.Id, It.IsAny<CancellationToken>()))
            .ReturnsAsync(payment);

        var sut = CreateSut();

        var result = await sut.Handle(
            new InitiateRefundCommand(payment.Id, 75_000m, "test"),
            CancellationToken.None);

        result.IsFailure.Should().BeTrue();
        result.Error.Should().Contain("Captured");
    }
}
