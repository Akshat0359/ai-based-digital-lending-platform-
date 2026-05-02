using System.Reflection;
using System.Text;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Options;
using VelocityCredit.Application.Abstractions;
using VelocityCredit.Application.Payments.WebhookHandlers;
using VelocityCredit.Infrastructure.Options;
using VelocityCredit.Infrastructure.Services;
using VelocityCredit.Infrastructure.Services.Razorpay;

namespace VelocityCredit.Infrastructure;

/// <summary>
/// Razorpay-specific DI module — Phase 02 §17.4. Centralises configuration of
/// <see cref="RazorpayOptions"/> validation, the typed <c>HttpClient</c>,
/// <see cref="IRazorpayService"/>, the webhook dispatcher, and the per-event
/// <see cref="IWebhookEventHandler"/> registry.
/// </summary>
public static partial class DependencyInjection
{
    /// <summary>
    /// Registers all Razorpay platform services. Idempotent — safe to call
    /// multiple times: every registration uses <c>TryAdd*</c> (or
    /// <c>TryAddEnumerable</c> for the per-event handler set), so a second
    /// invocation is a true no-op rather than producing duplicate handlers.
    /// </summary>
    public static IServiceCollection AddRazorpayPlatform(
        this IServiceCollection services,
        IConfiguration configuration)
    {
        // Bind + boot-time validate.
        services.AddOptions<RazorpayOptions>()
            .Bind(configuration.GetSection(RazorpayOptions.SectionName))
            .ValidateOnStart();
        services.TryAddEnumerable(ServiceDescriptor.Singleton<
            IValidateOptions<RazorpayOptions>, RazorpayOptionsValidator>());

        // Typed HttpClient — Basic auth headers are evaluated per request from
        // the live IOptionsMonitor snapshot so KeyId/Secret rotation does not
        // require a restart. AddHttpClient is itself idempotent for the named
        // client, but the message-handler registration must use TryAdd.
        services.TryAddTransient<RazorpayApiInstrumentationHandler>();
        services.AddHttpClient("Razorpay", (sp, client) =>
        {
            var options = sp.GetRequiredService<IOptionsMonitor<RazorpayOptions>>().CurrentValue;
            client.BaseAddress = new Uri(options.BaseUrl);
            var credentials = Convert.ToBase64String(
                Encoding.UTF8.GetBytes($"{options.KeyId}:{options.KeySecret}"));
            client.DefaultRequestHeaders.Authorization =
                new System.Net.Http.Headers.AuthenticationHeaderValue("Basic", credentials);
        })
        .AddHttpMessageHandler<RazorpayApiInstrumentationHandler>();

        services.TryAddScoped<IRazorpayService>(sp =>
        {
            var opts = sp.GetRequiredService<IOptionsMonitor<RazorpayOptions>>().CurrentValue;
            return opts.Mode switch
            {
                Domain.Enums.RazorpayMode.Mock => ActivatorUtilities.CreateInstance<MockRazorpayService>(sp),
                _ => ActivatorUtilities.CreateInstance<RazorpayService>(sp),
            };
        });
        services.TryAddSingleton<RazorpayMetrics>();
        services.TryAddSingleton<IRazorpayOptionsView, RazorpayOptionsView>();
        services.TryAddScoped<IDisbursementBalanceGuard, DisbursementBalanceGuard>();
        services.TryAddScoped<IRecurringChargePaymentResolver,
            global::VelocityCredit.Application.Payments.Services.RecurringChargePaymentResolver>();
        services.TryAddScoped<global::VelocityCredit.Application.Payments.Services.IRefundFinalizer,
            global::VelocityCredit.Application.Payments.Services.RefundFinalizer>();

        // Webhook dispatcher + per-event-type handlers (auto-discovered).
        services.TryAddScoped<IWebhookDispatcher, WebhookDispatcher>();
        RegisterWebhookHandlers(services);

        // Phase 04 §30.4 — register the Razorpay health check (cached per
        // RazorpayOptions.HealthCheckCacheSeconds; mode/key-prefix verified).
        // Tags include the legacy Phase 03 ["external","payment"] set as well as
        // the Phase 04 ["razorpay","ready"] tags so /health/razorpay, the
        // overall readiness probe, and the legacy tag-based filters all pick it
        // up from a single registration. (Avoids the double-probe bug where the
        // check ran twice per /health hit because two AddCheck calls collided.)
        services.AddHealthChecks().AddCheck<HealthChecks.RazorpayHealthCheck>(
            name: "razorpay",
            failureStatus: Microsoft.Extensions.Diagnostics.HealthChecks.HealthStatus.Degraded,
            tags: new[] { "razorpay", "ready", "external", "payment" });

        return services;
    }

    /// <summary>
    /// Auto-registers every concrete <see cref="IWebhookEventHandler"/> in the
    /// Application assembly. Uses <c>TryAddEnumerable</c> so repeated calls do
    /// not produce duplicate handler instances behind <c>IEnumerable&lt;…&gt;</c>.
    /// </summary>
    private static void RegisterWebhookHandlers(IServiceCollection services)
    {
        var applicationAssembly = typeof(PaymentCapturedHandler).Assembly;
        var handlerType = typeof(IWebhookEventHandler);

        foreach (var type in applicationAssembly.GetTypes())
        {
            if (type.IsAbstract || type.IsInterface || !type.IsClass)
                continue;
            if (!handlerType.IsAssignableFrom(type))
                continue;
            services.TryAddEnumerable(ServiceDescriptor.Scoped(handlerType, type));
        }
    }
}
