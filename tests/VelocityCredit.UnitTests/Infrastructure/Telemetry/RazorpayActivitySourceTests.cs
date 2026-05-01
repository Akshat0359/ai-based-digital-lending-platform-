using System.Diagnostics;
using FluentAssertions;
using VelocityCredit.Infrastructure.Telemetry;
using Xunit;

namespace VelocityCredit.UnitTests.Infrastructure.Telemetry;

[Trait("Category", "Unit")]
[Trait("Feature", "Razorpay")]
public class RazorpayActivitySourceTests
{
    [Fact]
    public void SourceName_matches_otel_registration()
    {
        // The string is hard-coded in VelocityCredit.ServiceDefaults/Extensions.cs
        // ".AddSource("VelocityCredit.Razorpay")". A typo here would silently
        // disable all Razorpay tracing — assert it explicitly.
        RazorpayActivitySource.SourceName.Should().Be("VelocityCredit.Razorpay");
        RazorpayActivitySource.Source.Name.Should().Be("VelocityCredit.Razorpay");
    }

    [Fact]
    public void Span_helpers_format_names_per_spec()
    {
        RazorpayActivitySource.WebhookDispatchSpan.Should().Be("razorpay.webhook.dispatch");
        RazorpayActivitySource.WebhookPersistSpan.Should().Be("razorpay.webhook.persist");
        RazorpayActivitySource.WebhookHandleSpan("payment.captured")
            .Should().Be("razorpay.webhook.handle.payment.captured");
        RazorpayActivitySource.ApiCallSpan("POST", "orders")
            .Should().Be("razorpay.api.POST orders");
    }

    [Fact]
    public void Source_emits_activities_when_a_listener_is_attached()
    {
        // Verifies the ActivitySource actually records spans — guards against
        // accidental "new ActivitySource(string.Empty)" regressions.
        var captured = new List<Activity>();
        using var listener = new ActivityListener
        {
            ShouldListenTo = src => src.Name == RazorpayActivitySource.SourceName,
            Sample = (ref ActivityCreationOptions<ActivityContext> _) => ActivitySamplingResult.AllData,
            ActivityStopped = a => captured.Add(a),
        };
        ActivitySource.AddActivityListener(listener);

        using (var act = RazorpayActivitySource.Source.StartActivity("test.span"))
        {
            act.Should().NotBeNull();
            act!.SetTag("razorpay.event_type", "payment.captured");
        }

        captured.Should().ContainSingle(a => a.OperationName == "test.span");
    }
}
