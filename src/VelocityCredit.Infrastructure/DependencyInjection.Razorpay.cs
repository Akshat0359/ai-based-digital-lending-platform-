using System.Reflection;
using System.Text;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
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
    /// multiple times (subsequent calls are no-ops thanks to TryAddSingleton).
    /// </summary>
    public static IServiceCollection AddRazorpayPlatform(
        this IServiceCollection services,
        IConfiguration configuration)
    {
        // Bind + boot-time validate.
        services.AddOptions<RazorpayOptions>()
            .Bind(configuration.GetSection(RazorpayOptions.SectionName))
            .ValidateOnStart();
        services.AddSingleton<IValidateOptions<RazorpayOptions>, RazorpayOptionsValidator>();

        // Typed HttpClient — Basic auth headers are evaluated per request from
        // current options so KeyId/Secret rotation does not require a restart.
        services.AddTransient<RazorpayApiInstrumentationHandler>();
        services.AddHttpClient("Razorpay", (sp, client) =>
        {
            var options = sp.GetRequiredService<IOptions<RazorpayOptions>>().Value;
            client.BaseAddress = new Uri(options.BaseUrl);
            var credentials = Convert.ToBase64String(
                Encoding.UTF8.GetBytes($"{options.KeyId}:{options.KeySecret}"));
            client.DefaultRequestHeaders.Authorization =
                new System.Net.Http.Headers.AuthenticationHeaderValue("Basic", credentials);
        })
        .AddHttpMessageHandler<RazorpayApiInstrumentationHandler>();

        services.AddScoped<IRazorpayService>(sp =>
        {
            var opts = sp.GetRequiredService<IOptions<RazorpayOptions>>().Value;
            return opts.Mode switch
            {
                Domain.Enums.RazorpayMode.Mock => ActivatorUtilities.CreateInstance<MockRazorpayService>(sp),
                _ => ActivatorUtilities.CreateInstance<RazorpayService>(sp),
            };
        });
        services.AddSingleton<RazorpayMetrics>();
        services.AddScoped<IDisbursementBalanceGuard, DisbursementBalanceGuard>();
        services.AddScoped<IRecurringChargePaymentResolver,
            global::VelocityCredit.Application.Payments.Services.RecurringChargePaymentResolver>();

        // Webhook dispatcher + per-event-type handlers (auto-discovered).
        services.AddScoped<IWebhookDispatcher, WebhookDispatcher>();
        RegisterWebhookHandlers(services);

        return services;
    }

    /// <summary>
    /// Auto-registers every concrete <see cref="IWebhookEventHandler"/> in the
    /// Application assembly. New handlers light up by simply existing.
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
            services.AddScoped(handlerType, type);
        }
    }
}
