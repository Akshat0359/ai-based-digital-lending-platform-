using System.Text.Json;
using FluentAssertions;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using VelocityCredit.Application.Abstractions;
using VelocityCredit.Application.Abstractions.Repositories.Payments;
using VelocityCredit.Application.Payments.WebhookHandlers;
using VelocityCredit.Domain.Entities.Admin;
using VelocityCredit.Domain.Entities.Payments;
using VelocityCredit.Domain.Enums;
using VelocityCredit.Domain.ValueObjects;
using Xunit;

namespace VelocityCredit.UnitTests.Application.Payments.WebhookHandlers;

public class PaymentFailedHandlerTests
{
    private readonly Mock<IUnitOfWork> _uow = new();
    private readonly Mock<IPaymentRepository> _payments = new();
    private readonly Mock<IPaymentStatusHistoryRepository> _history = new();

    public PaymentFailedHandlerTests()
    {
        _uow.SetupGet(u => u.Payments).Returns(_payments.Object);
        _uow.SetupGet(u => u.PaymentStatusHistory).Returns(_history.Object);
    }

    private PaymentFailedHandler Handler() => new(_uow.Object, NullLogger<PaymentFailedHandler>.Instance);

    private static (RazorpayEventEnvelope env, JsonElement payload) Build(
        string orderId, string? errorDescription = "Card declined")
    {
        var raw = JsonSerializer.Serialize(new
        {
            id = "evt_fail",
            entity = "event",
            @event = "payment.failed",
            contains = new[] { "payment" },
            payload = new
            {
                payment = new
                {
                    entity = new { id = "pay_x", order_id = orderId, error_description = errorDescription }
                }
            }
        });
        var doc = JsonDocument.Parse(raw);
        var env = global::VelocityCredit.Infrastructure.Services.Razorpay.WebhookDispatcher
            .ParseEnvelope(doc.RootElement, raw, "sig");
        return (env, env.TryGetEntity("payment"));
    }

    private static WebhookEvent NewRecord() =>
        WebhookEvent.Receive("evt_fail", "payment.failed", "acc", "{}", "sig", DateTime.UtcNow);

    [Fact]
    public async Task Skips_when_unknown_order()
    {
        _payments.Setup(p => p.GetByRazorpayOrderIdAsync(It.IsAny<string>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((Payment?)null);

        var (env, payload) = Build("order_unknown");
        var result = await Handler().HandleAsync(NewRecord(), env, payload, default);
        result.Outcome.Should().Be(HandlerOutcome.Skipped);
    }

    [Fact]
    public async Task Skips_when_already_failed()
    {
        var p = new Payment { Status = PaymentStatus.Failed, RazorpayOrderId = "o" };
        _payments.Setup(r => r.GetByRazorpayOrderIdAsync("o", It.IsAny<CancellationToken>()))
            .ReturnsAsync(p);
        var (env, payload) = Build("o");
        var result = await Handler().HandleAsync(NewRecord(), env, payload, default);
        result.Outcome.Should().Be(HandlerOutcome.Skipped);
        result.SkipReason.Should().Contain("idempotent");
    }

    [Theory]
    [InlineData(PaymentStatus.Captured)]
    [InlineData(PaymentStatus.PartiallyRefunded)]
    [InlineData(PaymentStatus.Refunded)]
    public async Task Skips_when_payment_already_captured(PaymentStatus status)
    {
        var p = new Payment { Status = status, RazorpayOrderId = "o" };
        _payments.Setup(r => r.GetByRazorpayOrderIdAsync("o", It.IsAny<CancellationToken>()))
            .ReturnsAsync(p);
        var (env, payload) = Build("o");
        var result = await Handler().HandleAsync(NewRecord(), env, payload, default);
        result.Outcome.Should().Be(HandlerOutcome.Skipped);
        result.SkipReason.Should().Contain("Capture wins");
    }

    [Fact]
    public async Task Marks_failed_with_reason_and_writes_history()
    {
        var p = new Payment
        {
            Id = Guid.NewGuid(),
            Status = PaymentStatus.Initiated,
            Amount = 100m,
            RazorpayOrderId = "o",
        };
        _payments.Setup(r => r.GetByRazorpayOrderIdAsync("o", It.IsAny<CancellationToken>()))
            .ReturnsAsync(p);

        var (env, payload) = Build("o", "Card declined by issuer");
        var result = await Handler().HandleAsync(NewRecord(), env, payload, default);

        result.Outcome.Should().Be(HandlerOutcome.Processed);
        p.Status.Should().Be(PaymentStatus.Failed);
        p.FailureReason.Should().Contain("Card declined");
        _history.Verify(h => h.AddAsync(
            It.Is<PaymentStatusHistory>(s =>
                s.ToStatus == PaymentStatus.Failed && s.Notes!.Contains("Card declined")),
            It.IsAny<CancellationToken>()), Times.Once);
    }
}
