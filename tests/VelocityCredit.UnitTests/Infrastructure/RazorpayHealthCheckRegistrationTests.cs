using FluentAssertions;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Diagnostics.HealthChecks;
using Microsoft.Extensions.Options;
using VelocityCredit.Infrastructure;
using VelocityCredit.Infrastructure.Options;
using Xunit;

namespace VelocityCredit.UnitTests.Infrastructure;

[Trait("Category", "Unit")]
[Trait("Feature", "DependencyInjection")]
public class RazorpayHealthCheckRegistrationTests
{
    /// <summary>
    /// Phase 04 §30.4 — guards against the regression where both
    /// <c>AddPhase3HealthChecks</c> and <c>AddRazorpayPlatform</c> registered
    /// a check named "razorpay", which doubled outbound API probes per
    /// /health hit and produced ambiguous reporting.
    /// </summary>
    [Fact]
    public void AddRazorpayPlatform_Registers_Razorpay_Health_Check_Exactly_Once()
    {
        // Arrange — minimal config that satisfies RazorpayOptions ValidateOnStart.
        var config = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["Razorpay:Mode"] = "Sandbox",
                ["Razorpay:KeyId"] = "rzp_test_xxxxxxxxxx",
                ["Razorpay:KeySecret"] = "secret_x",
                ["Razorpay:WebhookSecret"] = "whsec_x",
                ["Razorpay:BaseUrl"] = "https://api.razorpay.com",
                ["Razorpay:HealthCheckCacheSeconds"] = "30",
            })
            .Build();

        var services = new ServiceCollection();
        services.AddLogging();
        services.AddHttpClient();

        // Act — invoke the production registration entry point (idempotent on
        // its own; the regression was that the *separate* Phase3 module also
        // registered the same check).
        services.AddRazorpayPlatform(config);

        var sp = services.BuildServiceProvider();
        var hcOptions = sp.GetRequiredService<IOptions<HealthCheckServiceOptions>>().Value;
        var registrations = hcOptions.Registrations.ToList();

        // Assert — exactly one registration named "razorpay", with the
        // unified tag set so /health/razorpay and the legacy tag-based filters
        // both keep working.
        var razorpay = registrations.Where(r => r.Name == "razorpay").ToList();
        razorpay.Should().HaveCount(1, "duplicate registration produced two probes per /health hit");
        razorpay[0].Tags.Should().Contain("razorpay");
        razorpay[0].Tags.Should().Contain("ready");
        razorpay[0].Tags.Should().Contain("external");
        razorpay[0].Tags.Should().Contain("payment");
    }
}
