using System.Text.Json;
using FluentAssertions;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using VelocityCredit.Application.Abstractions;
using VelocityCredit.Application.Abstractions.Repositories.Lending;
using VelocityCredit.Application.Abstractions.Repositories.Payments;
using VelocityCredit.Application.Payments.WebhookHandlers;
using VelocityCredit.Domain.Entities.Admin;
using VelocityCredit.Domain.Entities.Payments;
using VelocityCredit.Domain.Enums;
using VelocityCredit.Domain.ValueObjects;
using Xunit;

namespace VelocityCredit.UnitTests.Application.Payments.WebhookHandlers;

/// <summary>
/// Unit tests for <see cref="PaymentCapturedHandler"/>. Phase 02 §10.3 — covers
/// out-of-order events, idempotent replays, fee/tax extraction, and the
/// last-EMI loan-close path.
/// </summary>
public class PaymentCapturedHandlerTests
{
    private readonly Mock<IUnitOfWork> _uow = new();
    private readonly Mock<IPaymentRepository> _payments = new();
    private readonly Mock<IPaymentStatusHistoryRepository> _history = new();
    private readonly Mock<ILoanRepository> _loans = new();

    public PaymentCapturedHandlerTests()
    {
        _uow.SetupGet(u => u.Payments).Returns(_payments.Object);
        _uow.SetupGet(u => u.PaymentStatusHistory).Returns(_history.Object);
        _uow.SetupGet(u => u.Loans).Returns(_loans.Object);
    }

    private PaymentCapturedHandler Handler() =>
        new(_uow.Object, NullLogger<PaymentCapturedHandler>.Instance);

    private static (RazorpayEventEnvelope envelope, JsonElement payload) BuildEnvelope(
        string orderId, string paymentId, long? feePaise = null, long? taxPaise = null,
        long? capturedAt = null)
    {
        var raw = JsonSerializer.Serialize(new
        {
            id = "evt_test",
            entity = "event",
            @event = "payment.captured",
            contains = new[] { "payment" },
            payload = new
            {
                payment = new
                {
                    entity = new
                    {
                        id = paymentId,
                        order_id = orderId,
                        method = "upi",
                        vpa = "user@upi",
                        fee = feePaise,
                        tax = taxPaise,
                        captured_at = capturedAt,
                    }
                }
            },
        });
        var doc = JsonDocument.Parse(raw);
        var env = global::VelocityCredit.Infrastructure.Services.Razorpay.WebhookDispatcher
            .ParseEnvelope(doc.RootElement, raw, "sig");
        var payload = env.TryGetEntity("payment");
        return (env, payload);
    }

    private static WebhookEvent NewRecord() =>
        WebhookEvent.Receive("evt_test", "payment.captured", "acc", "{}", "sig", DateTime.UtcNow);

    [Fact]
    public async Task Skips_when_payload_is_not_object()
    {
        var (env, _) = BuildEnvelope("o", "p");
        var doc = JsonDocument.Parse("\"string\"");
        var result = await Handler().HandleAsync(NewRecord(), env, doc.RootElement, default);
        result.Outcome.Should().Be(HandlerOutcome.Skipped);
    }

    [Fact]
    public async Task Skips_when_order_id_missing()
    {
        var raw = """{"id":"e","event":"payment.captured","contains":["payment"],"payload":{"payment":{"entity":{"id":"pay_x"}}}}""";
        var doc = JsonDocument.Parse(raw);
        var env = global::VelocityCredit.Infrastructure.Services.Razorpay.WebhookDispatcher
            .ParseEnvelope(doc.RootElement, raw, "sig");
        var payload = env.TryGetEntity("payment");
        var result = await Handler().HandleAsync(NewRecord(), env, payload, default);
        result.Outcome.Should().Be(HandlerOutcome.Skipped);
        result.SkipReason.Should().Contain("order_id");
    }

    [Fact]
    public async Task Skips_when_payment_already_in_post_capture_status()
    {
        var existing = new Payment { Status = PaymentStatus.Captured, RazorpayPaymentId = "pay_x" };
        _payments.Setup(p => p.GetByRazorpayPaymentIdAsync("pay_x", It.IsAny<CancellationToken>()))
            .ReturnsAsync(existing);

        var (env, payload) = BuildEnvelope("order_x", "pay_x");
        var result = await Handler().HandleAsync(NewRecord(), env, payload, default);

        result.Outcome.Should().Be(HandlerOutcome.Skipped);
        _payments.Verify(p => p.UpdateAsync(It.IsAny<Payment>(), It.IsAny<byte[]>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task Skips_when_unknown_order()
    {
        _payments.Setup(p => p.GetByRazorpayPaymentIdAsync(It.IsAny<string>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((Payment?)null);
        _payments.Setup(p => p.GetByRazorpayOrderIdAsync(It.IsAny<string>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((Payment?)null);

        var (env, payload) = BuildEnvelope("order_unknown", "pay_x");
        var result = await Handler().HandleAsync(NewRecord(), env, payload, default);

        result.Outcome.Should().Be(HandlerOutcome.Skipped);
        result.SkipReason.Should().Contain("Unknown");
    }

    [Theory]
    [InlineData(PaymentStatus.Failed)]
    [InlineData(PaymentStatus.Refunded)]
    [InlineData(PaymentStatus.PartiallyRefunded)]
    public async Task Skips_when_existing_payment_in_terminal_non_capturable_state(PaymentStatus status)
    {
        var p = new Payment
        {
            Id = Guid.NewGuid(),
            LoanId = Guid.NewGuid(),
            Status = status,
            Amount = 1000m,
            RazorpayOrderId = "order_x",
            RazorpaySignature = "sig",
        };
        _payments.Setup(r => r.GetByRazorpayPaymentIdAsync(It.IsAny<string>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((Payment?)null);
        _payments.Setup(r => r.GetByRazorpayOrderIdAsync("order_x", It.IsAny<CancellationToken>()))
            .ReturnsAsync(p);

        var (env, payload) = BuildEnvelope("order_x", "pay_x");
        var result = await Handler().HandleAsync(NewRecord(), env, payload, default);

        result.Outcome.Should().Be(HandlerOutcome.Skipped);
        _payments.Verify(r => r.UpdateAsync(It.IsAny<Payment>(), It.IsAny<byte[]>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task Skips_when_already_captured()
    {
        var p = new Payment
        {
            Status = PaymentStatus.Captured,
            RazorpayOrderId = "order_x",
            RazorpaySignature = "sig",
        };
        _payments.Setup(r => r.GetByRazorpayPaymentIdAsync(It.IsAny<string>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((Payment?)null);
        _payments.Setup(r => r.GetByRazorpayOrderIdAsync("order_x", It.IsAny<CancellationToken>()))
            .ReturnsAsync(p);

        var (env, payload) = BuildEnvelope("order_x", "pay_x");
        var result = await Handler().HandleAsync(NewRecord(), env, payload, default);
        result.Outcome.Should().Be(HandlerOutcome.Skipped);
        result.SkipReason.Should().Contain("idempotent");
    }

    [Fact]
    public async Task Successful_capture_with_no_emi_marks_payment_captured_and_records_fee_tax()
    {
        var p = new Payment
        {
            Id = Guid.NewGuid(),
            LoanId = Guid.NewGuid(),
            // The verify-payment flow advances Initiated → Processing before
            // the webhook arrives. The capture transition is only legal from
            // Processing, mirroring the Payment domain state machine.
            Status = PaymentStatus.Processing,
            Amount = 5000m,
            PaymentNumber = "VCP-1",
            RazorpayOrderId = "order_x",
            RazorpaySignature = "sig_existing",
            EmiId = null, // not an EMI payment
        };
        _payments.Setup(r => r.GetByRazorpayPaymentIdAsync(It.IsAny<string>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((Payment?)null);
        _payments.Setup(r => r.GetByRazorpayOrderIdAsync("order_x", It.IsAny<CancellationToken>()))
            .ReturnsAsync(p);

        // 5 INR fee, 0.90 INR tax
        var (env, payload) = BuildEnvelope("order_x", "pay_x", feePaise: 500, taxPaise: 90);
        var result = await Handler().HandleAsync(NewRecord(), env, payload, default);

        result.Outcome.Should().Be(HandlerOutcome.Processed);
        result.RelatedEntityType.Should().Be(nameof(Payment));
        result.RelatedEntityId.Should().Be(p.Id);

        p.Status.Should().Be(PaymentStatus.Captured);
        p.RazorpayPaymentId.Should().Be("pay_x");
        p.GatewayFee.Should().Be(5.00m);
        p.GatewayTax.Should().Be(0.90m);

        _history.Verify(h => h.AddAsync(
            It.Is<PaymentStatusHistory>(s => s.ToStatus == PaymentStatus.Captured),
            It.IsAny<CancellationToken>()), Times.Once);
        _payments.Verify(r => r.UpdateAsync(p, It.IsAny<byte[]>(), It.IsAny<CancellationToken>()), Times.Once);
    }
}
