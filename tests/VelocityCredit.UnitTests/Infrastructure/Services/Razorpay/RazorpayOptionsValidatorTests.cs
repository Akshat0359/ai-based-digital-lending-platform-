using FluentAssertions;
using VelocityCredit.Domain.Enums;
using VelocityCredit.Infrastructure.Options;
using VelocityCredit.Infrastructure.Services.Razorpay;
using Xunit;

namespace VelocityCredit.UnitTests.Infrastructure.Services.Razorpay;

/// <summary>
/// Unit tests for <see cref="RazorpayOptionsValidator"/>. Covers every rule in
/// Phase 02 §9.4: mode/key prefix mismatches, IP allow-list requirements,
/// non-Mock credential requirements, and BaseUrl validation.
/// </summary>
public class RazorpayOptionsValidatorTests
{
    private static RazorpayOptions Valid(RazorpayMode mode, string keyId) => new()
    {
        Mode = mode,
        KeyId = keyId,
        KeySecret = "secret",
        WebhookSecret = "wh_secret",
        BaseUrl = "https://api.razorpay.com/v1/",
        WebhookIpAllowList = mode == RazorpayMode.Live ? ["52.66.241.18"] : [],
    };

    [Fact]
    public void Live_with_live_key_and_allow_list_succeeds()
    {
        var v = new RazorpayOptionsValidator();
        var r = v.Validate(null, Valid(RazorpayMode.Live, "rzp_live_abc"));
        r.Succeeded.Should().BeTrue();
    }

    [Fact]
    public void Live_with_test_key_fails()
    {
        var v = new RazorpayOptionsValidator();
        var r = v.Validate(null, Valid(RazorpayMode.Live, "rzp_test_abc"));
        r.Failed.Should().BeTrue();
        r.FailureMessage.Should().Contain("rzp_live_");
    }

    [Fact]
    public void Live_with_empty_key_fails()
    {
        var v = new RazorpayOptionsValidator();
        var r = v.Validate(null, Valid(RazorpayMode.Live, ""));
        r.Failed.Should().BeTrue();
        r.FailureMessage.Should().Contain("KeyId is empty");
    }

    [Fact]
    public void Live_without_allow_list_fails()
    {
        var v = new RazorpayOptionsValidator();
        var opts = Valid(RazorpayMode.Live, "rzp_live_x");
        opts.WebhookIpAllowList = [];
        var r = v.Validate(null, opts);
        r.Failed.Should().BeTrue();
        r.FailureMessage.Should().Contain("WebhookIpAllowList");
    }

    [Fact]
    public void Sandbox_with_live_key_fails()
    {
        var v = new RazorpayOptionsValidator();
        var r = v.Validate(null, Valid(RazorpayMode.Sandbox, "rzp_live_oops"));
        r.Failed.Should().BeTrue();
        r.FailureMessage.Should().Contain("Sandbox");
    }

    [Fact]
    public void Sandbox_with_test_key_succeeds()
    {
        var v = new RazorpayOptionsValidator();
        var r = v.Validate(null, Valid(RazorpayMode.Sandbox, "rzp_test_abc"));
        r.Succeeded.Should().BeTrue();
    }

    [Fact]
    public void Sandbox_without_credentials_fails()
    {
        var v = new RazorpayOptionsValidator();
        var opts = Valid(RazorpayMode.Sandbox, "rzp_test_abc");
        opts.KeySecret = "";
        var r = v.Validate(null, opts);
        r.Failed.Should().BeTrue();
        r.FailureMessage.Should().Contain("KeySecret");
    }

    [Fact]
    public void Mock_with_empty_credentials_succeeds()
    {
        var v = new RazorpayOptionsValidator();
        var opts = new RazorpayOptions { Mode = RazorpayMode.Mock };
        var r = v.Validate(null, opts);
        r.Succeeded.Should().BeTrue();
    }

    [Theory]
    [InlineData("not-a-url")]
    [InlineData("ftp://api.razorpay.com/")]
    [InlineData("http://api.razorpay.com/")]
    public void Non_https_or_invalid_base_url_fails(string baseUrl)
    {
        var v = new RazorpayOptionsValidator();
        var opts = Valid(RazorpayMode.Sandbox, "rzp_test_abc");
        opts.BaseUrl = baseUrl;
        var r = v.Validate(null, opts);
        r.Failed.Should().BeTrue();
        r.FailureMessage.Should().Contain("BaseUrl");
    }

    [Fact]
    public void Null_options_fails_safely()
    {
        var v = new RazorpayOptionsValidator();
        var r = v.Validate(null, null!);
        r.Failed.Should().BeTrue();
    }

    [Fact]
    public void All_failures_are_aggregated()
    {
        var v = new RazorpayOptionsValidator();
        var opts = new RazorpayOptions
        {
            Mode = RazorpayMode.Live,
            KeyId = "rzp_test_wrong",
            KeySecret = "",
            WebhookSecret = "",
            BaseUrl = "http://insecure",
            WebhookIpAllowList = [],
        };
        var r = v.Validate(null, opts);
        r.Failed.Should().BeTrue();
        // Aggregated: live-key-prefix, allow-list, KeySecret, WebhookSecret, BaseUrl HTTPS.
        r.Failures.Should().HaveCountGreaterThanOrEqualTo(4);
    }

    // ── Phase 04 §27 — new options validation ──────────────────────────────

    [Fact]
    public void MaxWebhookBodyBytes_below_one_kilobyte_fails()
    {
        var v = new RazorpayOptionsValidator();
        var opts = Valid(RazorpayMode.Sandbox, "rzp_test_x");
        opts.MaxWebhookBodyBytes = 512;

        var r = v.Validate(null, opts);

        r.Failed.Should().BeTrue();
        r.Failures.Should().ContainMatch("*MaxWebhookBodyBytes*");
    }

    [Fact]
    public void MaxWebhookBodyBytes_default_passes()
    {
        var v = new RazorpayOptionsValidator();
        var opts = Valid(RazorpayMode.Sandbox, "rzp_test_x");
        // default = 64 KB

        var r = v.Validate(null, opts);

        r.Succeeded.Should().BeTrue();
    }

    [Fact]
    public void RefundDualApprovalThreshold_negative_fails()
    {
        var v = new RazorpayOptionsValidator();
        var opts = Valid(RazorpayMode.Sandbox, "rzp_test_x");
        opts.RefundDualApprovalThresholdRupees = -1m;

        var r = v.Validate(null, opts);

        r.Failed.Should().BeTrue();
        r.Failures.Should().ContainMatch("*RefundDualApprovalThresholdRupees*");
    }

    [Fact]
    public void RefundDualApprovalThreshold_zero_is_allowed()
    {
        var v = new RazorpayOptionsValidator();
        var opts = Valid(RazorpayMode.Sandbox, "rzp_test_x");
        opts.RefundDualApprovalThresholdRupees = 0m; // disable 4-eyes

        var r = v.Validate(null, opts);

        r.Succeeded.Should().BeTrue();
    }

    [Fact]
    public void HealthCheckCacheSeconds_negative_fails()
    {
        var v = new RazorpayOptionsValidator();
        var opts = Valid(RazorpayMode.Sandbox, "rzp_test_x");
        opts.HealthCheckCacheSeconds = -1;

        var r = v.Validate(null, opts);

        r.Failed.Should().BeTrue();
        r.Failures.Should().ContainMatch("*HealthCheckCacheSeconds*");
    }

    [Fact]
    public void HealthCheckCacheSeconds_zero_is_allowed_disables_caching()
    {
        var v = new RazorpayOptionsValidator();
        var opts = Valid(RazorpayMode.Sandbox, "rzp_test_x");
        opts.HealthCheckCacheSeconds = 0;

        var r = v.Validate(null, opts);

        r.Succeeded.Should().BeTrue();
    }
}
