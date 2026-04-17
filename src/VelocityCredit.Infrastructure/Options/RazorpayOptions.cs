namespace VelocityCredit.Infrastructure.Options;

public class RazorpayOptions
{
    public const string SectionName = "Razorpay";
    public string KeyId { get; set; } = string.Empty;
    public string KeySecret { get; set; } = string.Empty;
    public string WebhookSecret { get; set; } = string.Empty;
    public string BaseUrl { get; set; } = "https://api.razorpay.com/v1/";

    /// <summary>
    /// Razorpay Subscriptions plan ID used when setting up an auto-debit
    /// mandate (see <c>SetupAutoDebitCommandHandler</c>). Configure via
    /// <c>Razorpay:DefaultSubscriptionPlanId</c>. When empty, auto-debit
    /// setup will fail with a descriptive error.
    /// </summary>
    public string DefaultSubscriptionPlanId { get; set; } = string.Empty;
}
