using VelocityCredit.AdminApiClient.Configuration;
using VelocityCredit.AdminApiClient.Services;
using VelocityCredit.ApiClient.Authentication.Configuration;
using VelocityCredit.ApiClient.Authentication.Handlers;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Polly;
using Polly.Extensions.Http;

namespace VelocityCredit.AdminApiClient.Extensions;

/// <summary>
/// Extension methods for configuring Admin API client services.
/// <para>
/// This library is a thin companion to <c>VelocityCredit.ApiClient</c>: it only registers the
/// admin-specific typed HTTP clients and reuses the authentication infrastructure
/// (<c>ITokenStorage</c>, <c>AuthenticationMessageHandler</c>, <c>AuthenticationStateProvider</c>, etc.)
/// that <c>VelocityCredit.ApiClient</c> provides. Consumers MUST register <c>AddApiClientForWasm</c> /
/// <c>AddApiClientForServer</c> before calling <c>AddAdminApiClientForWasm</c> / <c>AddAdminApiClientForServer</c>.
/// </para>
/// </summary>
public static class AdminApiClientServiceCollectionExtensions
{
    /// <summary>
    /// Adds the Admin API typed HTTP clients for Blazor WebAssembly.
    /// Authentication services must already be registered via <c>AddApiClientForWasm</c>.
    /// </summary>
    public static IServiceCollection AddAdminApiClientForWasm(
        this IServiceCollection services,
        IConfiguration configuration)
    {
        return AddAdminApiClient(services, configuration);
    }

    /// <summary>
    /// Adds the Admin API typed HTTP clients for Blazor Server.
    /// Authentication services must already be registered via <c>AddApiClientForServer</c>.
    /// </summary>
    public static IServiceCollection AddAdminApiClientForServer(
        this IServiceCollection services,
        IConfiguration configuration)
    {
        return AddAdminApiClient(services, configuration);
    }

    /// <summary>
    /// Adds the Admin API typed HTTP clients with custom options for Blazor WebAssembly.
    /// Authentication services must already be registered via <c>AddApiClientForWasm</c>.
    /// </summary>
    public static IServiceCollection AddAdminApiClientForWasm(
        this IServiceCollection services,
        Action<AdminApiClientOptions> configureOptions)
    {
        return AddAdminApiClient(services, configureOptions);
    }

    /// <summary>
    /// Adds the Admin API typed HTTP clients with custom options for Blazor Server.
    /// Authentication services must already be registered via <c>AddApiClientForServer</c>.
    /// </summary>
    public static IServiceCollection AddAdminApiClientForServer(
        this IServiceCollection services,
        Action<AdminApiClientOptions> configureOptions)
    {
        return AddAdminApiClient(services, configureOptions);
    }

    private static IServiceCollection AddAdminApiClient(
        IServiceCollection services,
        IConfiguration configuration)
    {
        services.Configure<AdminApiClientOptions>(
            configuration.GetSection(AdminApiClientOptions.SectionName));

        var options = configuration
            .GetSection(AdminApiClientOptions.SectionName)
            .Get<AdminApiClientOptions>() ?? new AdminApiClientOptions();

        ConfigureHttpClients(services, options);
        return services;
    }

    private static IServiceCollection AddAdminApiClient(
        IServiceCollection services,
        Action<AdminApiClientOptions> configureOptions)
    {
        services.Configure(configureOptions);

        var options = new AdminApiClientOptions();
        configureOptions(options);

        ConfigureHttpClients(services, options);
        return services;
    }

    /// <summary>
    /// Configures all admin HttpClients with policies and handlers.
    /// </summary>
    private static void ConfigureHttpClients(
        IServiceCollection services,
        AdminApiClientOptions options)
    {
        // User and role management
        ConfigureHttpClient<IAdminUsersApiClient, AdminUsersApiClient>(services, options);
        ConfigureHttpClient<IAdminRolesApiClient, AdminRolesApiClient>(services, options);
        ConfigureHttpClient<IAdminUserRolesApiClient, AdminUserRolesApiClient>(services, options);
        ConfigureHttpClient<IAdminPermissionsApiClient, AdminPermissionsApiClient>(services, options);
        ConfigureHttpClient<IAdminRolePermissionsApiClient, AdminRolePermissionsApiClient>(services, options);
        ConfigureHttpClient<IAdminUserPermissionsApiClient, AdminUserPermissionsApiClient>(services, options);

        // Borrower and loan management
        ConfigureHttpClient<IAdminBorrowersApiClient, AdminBorrowersApiClient>(services, options);
        ConfigureHttpClient<IAdminLoansApiClient, AdminLoansApiClient>(services, options);
        ConfigureHttpClient<IAdminApplicationsApiClient, AdminApplicationsApiClient>(services, options);

        // Financial operations
        ConfigureHttpClient<IAdminDisbursementsApiClient, AdminDisbursementsApiClient>(services, options);
        ConfigureHttpClient<IAdminPaymentsApiClient, AdminPaymentsApiClient>(services, options);

        // Notifications and dashboard
        ConfigureHttpClient<IAdminNotificationsApiClient, AdminNotificationsApiClient>(services, options);
        ConfigureHttpClient<IAdminDashboardApiClient, AdminDashboardApiClient>(services, options);

        // Reconciliation and audit
        ConfigureHttpClient<IAdminReconciliationApiClient, AdminReconciliationApiClient>(services, options);
        ConfigureHttpClient<IAdminAuditLogApiClient, AdminAuditLogApiClient>(services, options);

        // Razorpay completion (Phase 03)
        ConfigureHttpClient<IAdminWebhooksApiClient, AdminWebhooksApiClient>(services, options);
        ConfigureHttpClient<IAdminDisputesApiClient, AdminDisputesApiClient>(services, options);
        ConfigureHttpClient<IAdminFundingApiClient, AdminFundingApiClient>(services, options);
        ConfigureHttpClient<IAdminRazorpayApiClient, AdminRazorpayApiClient>(services, options);

        // AI and analytics
        ConfigureHttpClient<IAdminAiApiClient, AdminAiApiClient>(services, options);
        ConfigureHttpClient<IAdminAnalyticsApiClient, AdminAnalyticsApiClient>(services, options);

        // System initialization (uses auth handler but the initialize endpoint is AllowAnonymous)
        ConfigureHttpClient<IAdminInitializationApiClient, AdminInitializationApiClient>(services, options);
    }

    /// <summary>
    /// Configures an individual HTTP client. Uses the fully qualified type name as the HttpClient
    /// registration name to avoid collisions with <c>VelocityCredit.ApiClient</c> types that share
    /// the same short name (e.g. both libraries expose <c>IAdminApplicationsApiClient</c>). The
    /// default <c>AddHttpClient&lt;T&gt;()</c> uses the short type name, which collides when both
    /// libraries are registered together.
    /// </summary>
    private static void ConfigureHttpClient<TInterface, TImplementation>(
        IServiceCollection services,
        AdminApiClientOptions options,
        bool useAuthHandler = true)
        where TInterface : class
        where TImplementation : class, TInterface
    {
        var clientName = typeof(TInterface).FullName!;

        // Resolve BaseAddress from IOptions at runtime so IPostConfigureOptions<AdminApiClientOptions>
        // (e.g. Aspire service discovery fallback) has already applied by the time the URL is read.
        var httpClientBuilder = services.AddHttpClient<TInterface, TImplementation>(clientName, (sp, client) =>
        {
            var resolvedOptions = sp.GetRequiredService<IOptions<AdminApiClientOptions>>().Value;
            client.BaseAddress = new Uri(resolvedOptions.BaseUrl);
            client.Timeout = TimeSpan.FromSeconds(resolvedOptions.TimeoutSeconds);
            client.DefaultRequestHeaders.Add("Accept", "application/json");
        });

        if (options.EnableRetryPolicy)
        {
            httpClientBuilder.AddPolicyHandler((serviceProvider, request) =>
                GetRetryPolicy(
                    options.RetryCount,
                    options.RetryBaseDelaySeconds,
                    serviceProvider.GetRequiredService<ILogger<TImplementation>>()));
        }

        if (options.EnableCircuitBreaker)
        {
            httpClientBuilder.AddPolicyHandler((serviceProvider, request) =>
                GetCircuitBreakerPolicy(
                    options.CircuitBreakerFailureThreshold,
                    options.CircuitBreakerDurationSeconds,
                    serviceProvider.GetRequiredService<ILogger<TImplementation>>()));
        }

        // Attach the shared VelocityCredit.ApiClient AuthenticationMessageHandler, which reads
        // the JWT token written to browser localStorage (or in-memory store) during login.
        // AutoAttachToken is resolved at request time from the configured AuthenticationOptions.
        if (useAuthHandler)
        {
            httpClientBuilder.AddHttpMessageHandler(sp =>
            {
                var authOptions = sp.GetRequiredService<IOptions<AuthenticationOptions>>().Value;
                if (!authOptions.AutoAttachToken)
                {
                    return new PassthroughHandler();
                }

                return sp.GetRequiredService<AuthenticationMessageHandler>();
            });
        }
    }

    /// <summary>
    /// A no-op <see cref="DelegatingHandler"/> used when token auto-attach is disabled. It
    /// relies on the base <see cref="DelegatingHandler.SendAsync"/> implementation, which
    /// forwards the request to <c>InnerHandler</c> without adding an <c>Authorization</c> header.
    /// </summary>
    private sealed class PassthroughHandler : DelegatingHandler
    {
    }

    /// <summary>
    /// Creates a retry policy with exponential backoff.
    /// </summary>
    private static IAsyncPolicy<HttpResponseMessage> GetRetryPolicy(
        int retryCount,
        double baseDelaySeconds,
        ILogger logger)
    {
        return HttpPolicyExtensions
            .HandleTransientHttpError()
            .Or<TaskCanceledException>()
            .WaitAndRetryAsync(
                retryCount,
                retryAttempt => TimeSpan.FromSeconds(baseDelaySeconds * Math.Pow(2, retryAttempt - 1)),
                onRetry: (outcome, timespan, retryAttempt, context) =>
                {
                    var statusCode = outcome.Result?.StatusCode.ToString() ?? "N/A";
                    var exceptionType = outcome.Exception?.GetType().Name ?? "None";

                    logger.LogWarning(
                        "Request to {RequestUri} failed (Status: {StatusCode}, Exception: {ExceptionType}). " +
                        "Waiting {Delay:0.00}s before retry {RetryAttempt}/{RetryCount}",
                        outcome.Result?.RequestMessage?.RequestUri ?? context.GetValueOrDefault("RequestUri"),
                        statusCode,
                        exceptionType,
                        timespan.TotalSeconds,
                        retryAttempt,
                        retryCount);
                });
    }

    /// <summary>
    /// Creates a circuit breaker policy.
    /// </summary>
    private static IAsyncPolicy<HttpResponseMessage> GetCircuitBreakerPolicy(
        int failureThreshold,
        int durationSeconds,
        ILogger logger)
    {
        return HttpPolicyExtensions
            .HandleTransientHttpError()
            .Or<TaskCanceledException>()
            .CircuitBreakerAsync(
                handledEventsAllowedBeforeBreaking: failureThreshold,
                durationOfBreak: TimeSpan.FromSeconds(durationSeconds),
                onBreak: (outcome, breakDelay) =>
                {
                    var statusCode = outcome.Result?.StatusCode.ToString() ?? "N/A";
                    var exceptionType = outcome.Exception?.GetType().Name ?? "None";

                    logger.LogError(
                        "Circuit breaker OPENED for {BreakDelay}s after {FailureThreshold} consecutive failures. " +
                        "Last failure - Status: {StatusCode}, Exception: {ExceptionType}, Request: {RequestUri}",
                        breakDelay.TotalSeconds,
                        failureThreshold,
                        statusCode,
                        exceptionType,
                        outcome.Result?.RequestMessage?.RequestUri);
                },
                onReset: () =>
                {
                    logger.LogInformation(
                        "Circuit breaker RESET - Normal operations resumed");
                },
                onHalfOpen: () =>
                {
                    logger.LogInformation(
                        "Circuit breaker HALF-OPEN - Testing service availability with next request");
                });
    }
}
