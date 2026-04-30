using System.Text.Json;
using FluentAssertions;
using Microsoft.Extensions.Logging.Abstractions;
using VelocityCredit.Application.Abstractions;
using VelocityCredit.Application.Payments.WebhookHandlers;
using VelocityCredit.Domain.Entities.Admin;
using VelocityCredit.Domain.ValueObjects;
using Xunit;

namespace VelocityCredit.UnitTests.Application.Payments.WebhookHandlers;

public class PaymentAuthorizedHandlerTests
{
    [Fact]
    public async Task Acks_authorized_event_as_processed()
    {
        var raw = """{"id":"evt_a","event":"payment.authorized","contains":["payment"],"payload":{"payment":{"entity":{"id":"pay_x","order_id":"order_x"}}}}""";
        var doc = JsonDocument.Parse(raw);
        var env = global::VelocityCredit.Infrastructure.Services.Razorpay.WebhookDispatcher
            .ParseEnvelope(doc.RootElement, raw, "sig");
        var record = WebhookEvent.Receive("evt_a", "payment.authorized", null, raw, "sig", DateTime.UtcNow);

        var handler = new PaymentAuthorizedHandler(NullLogger<PaymentAuthorizedHandler>.Instance);
        var r = await handler.HandleAsync(record, env, env.TryGetEntity("payment"), default);

        r.Outcome.Should().Be(HandlerOutcome.Processed);
        handler.EventType.Should().Be("payment.authorized");
    }
}
