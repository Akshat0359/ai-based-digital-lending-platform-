using FluentAssertions;
using VelocityCredit.Infrastructure.Logging;
using Xunit;

namespace VelocityCredit.UnitTests.Infrastructure.Logging;

[Trait("Category", "Unit")]
[Trait("Feature", "Razorpay")]
public class RazorpayLogRedactorTests
{
    [Fact]
    public void RedactJson_replaces_top_level_secret_property()
    {
        var json = """{"KeyId":"rzp_test_x","KeySecret":"super-secret"}""";

        var redacted = RazorpayLogRedactor.RedactJson(json);

        redacted.Should().NotContain("super-secret");
        redacted.Should().Contain(RazorpayLogRedactor.Placeholder);
        redacted.Should().Contain("rzp_test_x"); // non-sensitive value preserved
    }

    [Fact]
    public void RedactJson_walks_nested_objects()
    {
        // Razorpay envelope shape: payload.payment.entity.card / vpa / bank_account
        var json = """
        {
          "event": "payment.captured",
          "payload": {
            "payment": {
              "entity": {
                "id": "pay_abc",
                "card": {"last4":"4242"},
                "vpa": "user@upi",
                "bank_account": {"account_number":"123456"}
              }
            }
          }
        }
        """;

        var redacted = RazorpayLogRedactor.RedactJson(json);

        redacted.Should().NotContain("4242");
        redacted.Should().NotContain("user@upi");
        redacted.Should().NotContain("123456");
        redacted.Should().Contain("\"id\":\"pay_abc\""); // non-sensitive payment id is preserved
    }

    [Fact]
    public void RedactJson_handles_arrays()
    {
        var json = """{"items":[{"card":"x"},{"card":"y"}]}""";

        var redacted = RazorpayLogRedactor.RedactJson(json);

        redacted.Should().NotContain("\"x\"");
        redacted.Should().NotContain("\"y\"");
    }

    [Fact]
    public void RedactJson_falls_back_to_substring_redaction_for_non_json_input()
    {
        var raw = "Authorization: Basic abc==";

        var redacted = RazorpayLogRedactor.RedactJson(raw);

        redacted.Should().NotContain("abc==");
        redacted.Should().Contain(RazorpayLogRedactor.Placeholder);
    }

    [Fact]
    public void RedactJson_returns_empty_for_null_or_empty_input()
    {
        RazorpayLogRedactor.RedactJson(null).Should().BeEmpty();
        RazorpayLogRedactor.RedactJson(string.Empty).Should().BeEmpty();
    }

    [Fact]
    public void RedactJson_is_case_insensitive_on_property_names()
    {
        var json = """{"webhook_secret":"abc","WEBHOOK_SECRET":"def","WebHookSecret":"ghi"}""";

        var redacted = RazorpayLogRedactor.RedactJson(json);

        redacted.Should().NotContain("\"abc\"");
        redacted.Should().NotContain("\"def\"");
        redacted.Should().NotContain("\"ghi\"");
    }

    [Fact]
    public void RedactJson_preserves_non_string_property_values_when_not_sensitive()
    {
        var json = """{"amount":12345,"flag":true,"missing":null}""";

        var redacted = RazorpayLogRedactor.RedactJson(json);

        redacted.Should().Contain("12345");
        redacted.Should().Contain("true");
        redacted.Should().Contain("null");
    }

    [Theory]
    [InlineData("Authorization", "Basic abc", true)]
    [InlineData("authorization", "Bearer xyz", true)]
    [InlineData("X-Razorpay-Signature", "signedhash", true)]
    [InlineData("Cookie", "session=foo", true)]
    [InlineData("Content-Type", "application/json", false)]
    [InlineData("X-Request-Id", "req-1", false)]
    public void RedactHeader_replaces_only_sensitive_header_values(string name, string value, bool shouldBeRedacted)
    {
        var redacted = RazorpayLogRedactor.RedactHeader(name, value);

        if (shouldBeRedacted)
        {
            redacted.Should().Be(RazorpayLogRedactor.Placeholder);
            redacted.Should().NotContain(value);
        }
        else
        {
            redacted.Should().Be(value);
        }
    }

    [Fact]
    public void RedactJson_does_not_throw_on_truncated_json_input()
    {
        // Edge case: log line accidentally truncated mid-JSON. Must not throw,
        // and must still scrub the visible secret using the substring fallback.
        var raw = """{"KeySecret":"abc","tail""";

        var redacted = RazorpayLogRedactor.RedactJson(raw);

        redacted.Should().NotContain("\"abc\"");
    }

    [Fact]
    public void IsSensitiveProperty_treats_unknown_properties_as_safe()
    {
        RazorpayLogRedactor.IsSensitiveProperty("amount").Should().BeFalse();
        RazorpayLogRedactor.IsSensitiveProperty(null).Should().BeFalse();
        RazorpayLogRedactor.IsSensitiveProperty(string.Empty).Should().BeFalse();
        RazorpayLogRedactor.IsSensitiveProperty("KeySecret").Should().BeTrue();
        RazorpayLogRedactor.IsSensitiveProperty("keysecret").Should().BeTrue();
        RazorpayLogRedactor.IsSensitiveProperty("card").Should().BeTrue();
    }
}
