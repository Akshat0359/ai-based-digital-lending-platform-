using VelocityCredit.AdminApiClient.Authentication.Configuration;
using VelocityCredit.AdminApiClient.Authentication.Handlers;
using VelocityCredit.AdminApiClient.Authentication.Providers;
using VelocityCredit.AdminApiClient.Authentication.Services;
using VelocityCredit.AdminApiClient.Authentication.Storage;
using VelocityCredit.AdminApiClient.Configuration;
using VelocityCredit.AdminApiClient.Services;
using Microsoft.AspNetCore.Components.Authorization;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Polly;
using Polly.Extensions.Http;

namespace VelocityCredit.AdminApiClient.Extensions;

/// <summary>
/// Extension methods for configuring Admin API client services.
/// </summary>
public static class AdminApiClientServiceCollectionExtensions
{
    /// <summary>
    /// Adds the Admin API client services with authentication for Blazor WebAssembly applications.
    /// Uses singleton lifetime for token storage (single-user context).
    /// </summary>
    /// <param name="services">The service collection.</param>
    /// <param name="configuration">The configuration.</param>
    /// <param name="configureAuthentication">Optional action to configure authentication.</param>
    /// <returns>The service collection for chaining.</returns>
    public static IServiceCollection AddAdminApiClientForWasm(
        this IServiceCollection services,
        IConfiguration configuration,
        Action<AuthenticationOptions>? configureAuthentication = null)
    {
        return AddAdminApiClient(services, configuration, configureAuthentication, isWasm: true);
    }

    /// <summary>
    /// Adds the Admin API client services with authentication for Blazor Server applications.
    /// Uses scoped lifetime for token storage (per-user/per-circuit isolation).
    /// </summary>
    /// <param name="services">The service collection.</param>
    /// <param name="configuration">The configuration.</param>
    /// <param name="configureAuthentication">Optional action to configure authentication.</param>
    /// <returns>The service collection for chaining.</returns>
    public static IServiceCollection AddAdminApiClientForServer(
        this IServiceCollection services,
        IConfiguration configuration,
        Action<AuthenticationOptions>? configureAuthentication = null)
    {
        return AddAdminApiClient(services, configuration, configureAuthentication, isWasm: false);
    }

    /// <summary>
    /// Adds the Admin API client services to the service collection with custom configuration for WASM.
    /// </summary>
    /// <param name="services">The service collection.</param>
    /// <param name="configureOptions">Action to configure the Admin API client options.</param>
    /// <param name="configureAuthentication">Optional action to configure authentication.</param>
    /// <returns>The service collection for chaining.</returns>
    public static IServiceCollection AddAdminApiClientForWasm(
        this IServiceCollection services,
        Action<AdminApiClientOptions> configureOptions,
        Action<AuthenticationOptions>? configureAuthentication = null)
    {
        return AddAdminApiClient(services, configureOptions, configureAuthentication, isWasm: true);
    }

    /// <summary>
    /// Adds the Admin API client services to the service collection with custom configuration for Server.
    /// </summary>
    /// <param name="services">The service collection.</param>
    /// <param name="configureOptions">Action to configure the Admin API client options.</param>
    /// <param name="configureAuthentication">Optional action to configure authentication.</param>
    /// <returns>The service collection for chaining.</returns>
    public static IServiceCollection AddAdminApiClientForServer(
        this IServiceCollection services,
        Action<AdminApiClientOptions> configureOptions,
        Action<AuthenticationOptions>? configureAuthentication = null)
    {
        return AddAdminApiClient(services, configureOptions, configureAuthentication, isWasm: false);
    }

    /// <summary>
    /// Core method to add Admin API client with configuration.
    /// </summary>
    private static IServiceCollection AddAdminApiClient(
        IServiceCollection services,
        IConfiguration configuration,
        Action<AuthenticationOptions>? configureAuthentication,
        bool isWasm)
    {
        // Bind configuration
        services.Configure<AdminApiClientOptions>(
            configuration.GetSection(AdminApiClientOptions.SectionName));

        var options = configuration
            .GetSection(AdminApiClientOptions.SectionName)
            .Get<AdminApiClientOptions>() ?? new AdminApiClientOptions();

        var authOptions = ConfigureAuthentication(services, configuration, configureAuthentication);

        RegisterAuthenticationServices(services, authOptions, isWasm);
        ConfigureHttpClients(services, options, authOptions);

        return services;
    }

    /// <summary>
    /// Core method to add Admin API client with custom configuration.
    /// </summary>
    private static IServiceCollection AddAdminApiClient(
        IServiceCollection services,
        Action<AdminApiClientOptions> configureOptions,
        Action<AuthenticationOptions>? configureAuthentication,
        bool isWasm)
    {
        services.Configure(configureOptions);

        var options = new AdminApiClientOptions();
        configureOptions(options);

        var authOptions = new AuthenticationOptions();
        if (configureAuthentication != null)
        {
            services.Configure(configureAuthentication);
            configureAuthentication(authOptions);
        }

        RegisterAuthenticationServices(services, authOptions, isWasm);
        ConfigureHttpClients(services, options, authOptions);

        return services;
    }

    /// <summary>
    /// Configures authentication options.
    /// </summary>
    private static AuthenticationOptions ConfigureAuthentication(
        IServiceCollection services,
        IConfiguration configuration,
        Action<AuthenticationOptions>? configureAuthentication)
    {
        var authOptions = new AuthenticationOptions();

        if (configureAuthentication != null)
        {
            services.Configure(configureAuthentication);
            configureAuthentication(authOptions);
        }
        else
        {
            services.Configure<AuthenticationOptions>(
                configuration.GetSection(AuthenticationOptions.SectionName));
            authOptions = configuration
                .GetSection(AuthenticationOptions.SectionName)
                .Get<AuthenticationOptions>() ?? new AuthenticationOptions();
        }

        return authOptions;
    }

    /// <summary>
    /// Registers authentication services based on hosting model.
    /// </summary>
    private static void RegisterAuthenticationServices(
        IServiceCollection services,
        AuthenticationOptions options,
        bool isWasm)
    {
        if (isWasm)
        {
            RegisterAuthenticationServicesForWasm(services, options);
        }
        else
        {
            RegisterAuthenticationServicesForServer(services, options);
        }
    }

    /// <summary>
    /// Configures all HttpClients with policies and handlers.
    /// </summary>
    private static void ConfigureHttpClients(
        IServiceCollection services,
        AdminApiClientOptions options,
        AuthenticationOptions authOptions)
    {
        // User and role management
        ConfigureHttpClient<IAdminUsersApiClient, AdminUsersApiClient>(services, options, authOptions);
        ConfigureHttpClient<IAdminRolesApiClient, AdminRolesApiClient>(services, options, authOptions);
        ConfigureHttpClient<IAdminUserRolesApiClient, AdminUserRolesApiClient>(services, options, authOptions);
        ConfigureHttpClient<IAdminPermissionsApiClient, AdminPermissionsApiClient>(services, options, authOptions);
        ConfigureHttpClient<IAdminRolePermissionsApiClient, AdminRolePermissionsApiClient>(services, options, authOptions);
        ConfigureHttpClient<IAdminUserPermissionsApiClient, AdminUserPermissionsApiClient>(services, options, authOptions);

        // Borrower and loan management
        ConfigureHttpClient<IAdminBorrowersApiClient, AdminBorrowersApiClient>(services, options, authOptions);
        ConfigureHttpClient<IAdminLoansApiClient, AdminLoansApiClient>(services, options, authOptions);
        ConfigureHttpClient<IAdminApplicationsApiClient, AdminApplicationsApiClient>(services, options, authOptions);

        // Financial operations
        ConfigureHttpClient<IAdminDisbursementsApiClient, AdminDisbursementsApiClient>(services, options, authOptions);
        ConfigureHttpClient<IAdminPaymentsApiClient, AdminPaymentsApiClient>(services, options, authOptions);

        // Notifications and dashboard
        ConfigureHttpClient<IAdminNotificationsApiClient, AdminNotificationsApiClient>(services, options, authOptions);
        ConfigureHttpClient<IAdminDashboardApiClient, AdminDashboardApiClient>(services, options, authOptions);

        // Reconciliation and audit
        ConfigureHttpClient<IAdminReconciliationApiClient, AdminReconciliationApiClient>(services, options, authOptions);
        ConfigureHttpClient<IAdminAuditLogApiClient, AdminAuditLogApiClient>(services, options, authOptions);

        // AI and analytics
        ConfigureHttpClient<IAdminAiApiClient, AdminAiApiClient>(services, options, authOptions);
        ConfigureHttpClient<IAdminAnalyticsApiClient, AdminAnalyticsApiClient>(services, options, authOptions);

        // System initialization (uses auth handler but the initialize endpoint is AllowAnonymous)
        ConfigureHttpClient<IAdminInitializationApiClient, AdminInitializationApiClient>(services, options, authOptions);
    }

    /// <summary>
    /// Configures an individual HTTP client.
    /// </summary>
    private static void ConfigureHttpClient<TInterface, TImplementation>(
        IServiceCollection services,
        AdminApiClientOptions options,
        AuthenticationOptions authOptions,
        bool useAuthHandler = true)
        where TInterface : class
        where TImplementation : class, TInterface
    {
        // Use the fully qualified type name as the HttpClient registration name to avoid
        // collisions with VelocityCredit.ApiClient types that share the same short name
        // (e.g. both projects have IAdminApplicationsApiClient). The default AddHttpClient<T>()
        // uses the short type name, which collides when both libraries are registered together.
        // Also use the (IServiceProvider, HttpClient) overload so BaseAddress is resolved from
        // the DI options pipeline at runtime, ensuring IPostConfigureOptions<AdminApiClientOptions>
        // (e.g. Aspire service discovery fallback) has already applied by the time we read BaseUrl.
        var clientName = typeof(TInterface).FullName!;
        var httpClientBuilder = services.AddHttpClient<TInterface, TImplementation>(clientName, (sp, client) =>
        {
            var resolvedOptions = sp.GetRequiredService<IOptions<AdminApiClientOptions>>().Value;
            client.BaseAddress = new Uri(resolvedOptions.BaseUrl);
            client.Timeout = TimeSpan.FromSeconds(resolvedOptions.TimeoutSeconds);
            client.DefaultRequestHeaders.Add("Accept", "application/json");
        });

        // Add retry policy if enabled
        if (options.EnableRetryPolicy)
        {
            httpClientBuilder.AddPolicyHandler((serviceProvider, request) =>
                GetRetryPolicy(
                    options.RetryCount,
                    options.RetryBaseDelaySeconds,
                    serviceProvider.GetRequiredService<ILogger<TImplementation>>()));
        }

        // Add circuit breaker if enabled
        if (options.EnableCircuitBreaker)
        {
            httpClientBuilder.AddPolicyHandler((serviceProvider, request) =>
                GetCircuitBreakerPolicy(
                    options.CircuitBreakerFailureThreshold,
                    options.CircuitBreakerDurationSeconds,
                    serviceProvider.GetRequiredService<ILogger<TImplementation>>()));
        }

        // Add authentication handler if enabled and requested
        if (useAuthHandler && authOptions.AutoAttachToken)
        {
            httpClientBuilder.AddHttpMessageHandler<AuthenticationMessageHandler>();
        }
    }

    /// <summary>
    /// Registers authentication services for Blazor WebAssembly with singleton token storage.
    /// </summary>
    private static void RegisterAuthenticationServicesForWasm(
        IServiceCollection services,
        AuthenticationOptions options)
    {
        // Register token storage as SINGLETON for WASM (single-user context)
        if (options.UseBrowserStorage)
        {
            services.AddSingleton<ITokenStorage, BrowserLocalTokenStorage>();
        }
        else
        {
            services.AddSingleton<ITokenStorage, InMemoryTokenStorage>();
        }

        // Register core authentication services
        services.AddScoped<ITokenManager, TokenManager>();
        services.AddTransient<AuthenticationMessageHandler>();

        // Register authentication state provider for Blazor
        services.AddScoped<ApiAuthenticationStateProvider>();
        services.AddScoped<AuthenticationStateProvider>(sp =>
            sp.GetRequiredService<ApiAuthenticationStateProvider>());
    }

    /// <summary>
    /// Registers authentication services for Blazor Server with scoped token storage.
    /// </summary>
    private static void RegisterAuthenticationServicesForServer(
        IServiceCollection services,
        AuthenticationOptions options)
    {
        // Register token storage as SCOPED for Server (per-user/per-circuit isolation)
        // Note: Browser storage is not used for Server, always use in-memory
        services.AddScoped<ITokenStorage, InMemoryTokenStorage>();

        // Register core authentication services
        services.AddScoped<ITokenManager, TokenManager>();
        services.AddTransient<AuthenticationMessageHandler>();

        // Register authentication state provider for Blazor
        services.AddScoped<ApiAuthenticationStateProvider>();
        services.AddScoped<AuthenticationStateProvider>(sp =>
            sp.GetRequiredService<ApiAuthenticationStateProvider>());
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
            .Or<TaskCanceledException>() // Handle timeouts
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
            .Or<TaskCanceledException>() // Handle timeouts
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
