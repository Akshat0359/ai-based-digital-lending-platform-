using Microsoft.Extensions.Options;
using VelocityCredit.Domain.Enums;
using VelocityCredit.Infrastructure.Options;

namespace VelocityCredit.Infrastructure.Services.Razorpay;

/// <summary>
/// Boot-time validator for <see cref="RazorpayOptions"/>. Fails fast when
/// configuration is inconsistent with the declared <see cref="RazorpayMode"/>.
/// Phase 02 §9.4.
/// </summary>
/// <remarks>
/// Rules:
/// <list type="number">
/// <item><description><c>Live</c> mode requires a <c>rzp_live_*</c> key id.</description></item>
/// <item><description><c>Sandbox</c> must not use a <c>rzp_live_*</c> key id (operator likely set the wrong env-var bundle).</description></item>
/// <item><description><c>Live</c> mode requires a non-empty <c>WebhookIpAllowList</c>.</description></item>
/// <item><description>Any non-Mock mode requires non-empty <c>KeyId</c>, <c>KeySecret</c>, <c>WebhookSecret</c>.</description></item>
/// <item><description><c>BaseUrl</c>, when supplied, must be a valid HTTPS URL.</description></item>
/// </list>
/// </remarks>
public sealed class RazorpayOptionsValidator : IValidateOptions<RazorpayOptions>
{
    private const string LiveKeyPrefix = "rzp_live_";

    public ValidateOptionsResult Validate(string? name, RazorpayOptions options)
    {
        if (options is null)
            return ValidateOptionsResult.Fail("RazorpayOptions instance was null.");

        var failures = new List<string>();

        var keyId = options.KeyId ?? string.Empty;
        switch (options.Mode)
        {
            case RazorpayMode.Live:
                if (string.IsNullOrWhiteSpace(keyId))
                    failures.Add("Razorpay:Mode is 'Live' but Razorpay:KeyId is empty.");
                else if (!keyId.StartsWith(LiveKeyPrefix, StringComparison.Ordinal))
                    failures.Add(
                        $"Razorpay:Mode is 'Live' but Razorpay:KeyId does not start with '{LiveKeyPrefix}'. " +
                        "Refusing to start with sandbox keys in Live mode.");
                break;

            case RazorpayMode.Sandbox:
                if (!string.IsNullOrWhiteSpace(keyId)
                    && keyId.StartsWith(LiveKeyPrefix, StringComparison.Ordinal))
                {
                    failures.Add(
                        $"Razorpay:Mode is 'Sandbox' but Razorpay:KeyId starts with '{LiveKeyPrefix}'. " +
                        "Operator likely set the wrong env-var bundle.");
                }
                break;

            case RazorpayMode.Mock:
                // No prefix rule for Mock. Empty values are allowed.
                break;
        }

        if (options.Mode == RazorpayMode.Live
            && (options.WebhookIpAllowList is null || options.WebhookIpAllowList.Length == 0))
        {
            failures.Add(
                "Razorpay:Mode is 'Live' but Razorpay:WebhookIpAllowList is empty. " +
                "Live deployments must enumerate Razorpay's published webhook IPs.");
        }

        if (options.Mode != RazorpayMode.Mock)
        {
            if (string.IsNullOrWhiteSpace(options.KeyId))
                failures.Add("Razorpay:KeyId is required outside Mock mode.");
            if (string.IsNullOrWhiteSpace(options.KeySecret))
                failures.Add("Razorpay:KeySecret is required outside Mock mode.");
            if (string.IsNullOrWhiteSpace(options.WebhookSecret))
                failures.Add("Razorpay:WebhookSecret is required outside Mock mode.");
        }

        if (!string.IsNullOrWhiteSpace(options.BaseUrl))
        {
            if (!Uri.TryCreate(options.BaseUrl, UriKind.Absolute, out var uri))
            {
                failures.Add($"Razorpay:BaseUrl is not a valid absolute URL: '{options.BaseUrl}'.");
            }
            else if (!string.Equals(uri.Scheme, Uri.UriSchemeHttps, StringComparison.OrdinalIgnoreCase))
            {
                failures.Add($"Razorpay:BaseUrl must use HTTPS, but was '{uri.Scheme}'.");
            }
        }

        return failures.Count == 0
            ? ValidateOptionsResult.Success
            : ValidateOptionsResult.Fail(failures);
    }
}
