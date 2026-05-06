using System.Text;
using VelocityCredit.Application.Abstractions;
using VelocityCredit.Application.Abstractions.AI;
using VelocityCredit.Application.Abstractions.Authentication;
using VelocityCredit.Application.Abstractions.Repositories;
using VelocityCredit.Application.Abstractions.Repositories.Lending;
using VelocityCredit.Application.Abstractions.Repositories.Payments;
using VelocityCredit.Application.AI.Services;
using VelocityCredit.Application.Analytics;
using VelocityCredit.Domain.Abstractions;
using VelocityCredit.Domain.ValueObjects;
using VelocityCredit.Infrastructure.AI.Chatbot;
using VelocityCredit.Infrastructure.AI.Mappers;
using VelocityCredit.Infrastructure.AI.Security;
using VelocityCredit.Infrastructure.AI.Services;
using VelocityCredit.Infrastructure.Authentication;
using VelocityCredit.Infrastructure.Bureau;
using VelocityCredit.Infrastructure.HealthChecks;
using VelocityCredit.Infrastructure.Jobs;
using VelocityCredit.Infrastructure.Options;
using VelocityCredit.Infrastructure.Parsers;
using VelocityCredit.Infrastructure.Persistence;
using VelocityCredit.Infrastructure.Repositories;
using VelocityCredit.Infrastructure.Repositories.Payments;
using VelocityCredit.Infrastructure.Services;
using VelocityCredit.Infrastructure.Storage;
using VelocityCredit.Infrastructure.Telemetry;
using VelocityCredit.Infrastructure.Time;

using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Tokens;

namespace VelocityCredit.Infrastructure;

/// <summary>
/// Extension methods for registering Infrastructure layer services.
/// Follows Clean Architecture principles with dependency inversion.
/// </summary>
public static partial class DependencyInjection
{
    /// <summary>
    /// Adds all Infrastructure layer services to the dependency injection container.
    /// </summary>
    public static IServiceCollection AddInfrastructure(
        this IServiceCollection services,
        IConfiguration configuration,
        IHostEnvironment environment,
        bool enableBackgroundJobs = true)
    {
        services.AddDatabase(configuration);
        services.AddAuthenticationServices(configuration, environment);
        services.AddRepositories();
        services.AddInfrastructureServices();
        services.AddPhase3Services(configuration, environment, enableBackgroundJobs);
        services.AddPhase4AiServices(configuration);
        services.AddPhase5AdminServices(configuration, enableBackgroundJobs);
        services.AddBureauServices(configuration);

        services.AddPhase3HealthChecks();
        services.AddPhase4HealthChecks();
        services.AddPhase5HealthChecks();

        services.AddPhase3Metrics();
        services.AddPhase5Metrics();

        return services;
    }

    private static IServiceCollection AddDatabase(
        this IServiceCollection services,
        IConfiguration configuration)
    {
        var connectionString = configuration.GetConnectionString("Sql")
            ?? configuration.GetConnectionString("velocitycreditdb")
            ?? throw new InvalidOperationException("Database connection string not configured");

        services.AddDbContext<ApplicationDbContext>(options =>
            options.UseSqlServer(
                connectionString,
                sqlOptions =>
                {
                    sqlOptions.EnableRetryOnFailure(
                        maxRetryCount: 5,
                        maxRetryDelay: TimeSpan.FromSeconds(30),
                        errorNumbersToAdd: null);
                    sqlOptions.CommandTimeout(30);
                    sqlOptions.MigrationsAssembly(typeof(ApplicationDbContext).Assembly.FullName);
                }));

        return services;
    }

    private static IServiceCollection AddAuthenticationServices(
        this IServiceCollection services,
        IConfiguration configuration,
        IHostEnvironment environment)
    {
        services.AddScoped<IPasswordHasher, PasswordHasher>();
        services.AddScoped<IJwtTokenService, JwtTokenService>();
        services.AddScoped<IAuthenticationService, AuthenticationService>();

        services.Configure<RegistrationOptions>(
            configuration.GetSection(RegistrationOptions.SectionName));

        services.AddScoped<IPasswordValidator, PasswordValidator>();
        services.Configure<JwtOptions>(configuration.GetSection(JwtOptions.SectionName));

        services.Configure<PasswordPolicyOptions>(options =>
        {
            configuration.GetSection(PasswordPolicyOptions.SectionName).Bind(options);
            options.Validate();
        });

        var jwtOptions = configuration
            .GetSection(JwtOptions.SectionName)
            .Get<JwtOptions>() ?? throw new InvalidOperationException("JWT configuration is missing");

        jwtOptions.Validate();

        services.AddAuthentication(options =>
        {
            options.DefaultAuthenticateScheme = JwtBearerDefaults.AuthenticationScheme;
            options.DefaultChallengeScheme = JwtBearerDefaults.AuthenticationScheme;
            options.DefaultScheme = JwtBearerDefaults.AuthenticationScheme;
        })
        .AddJwtBearer(options =>
        {
            var key = Encoding.UTF8.GetBytes(jwtOptions.Secret);

            options.SaveToken = true;
            options.RequireHttpsMetadata = !environment.IsDevelopment();

            options.TokenValidationParameters = new TokenValidationParameters
            {
                ValidateIssuer = true,
                ValidateAudience = true,
                ValidateLifetime = true,
                ValidateIssuerSigningKey = true,
                ClockSkew = TimeSpan.FromMinutes(5),
                ValidIssuer = jwtOptions.Issuer,
                ValidAudience = jwtOptions.Audience,
                IssuerSigningKey = new SymmetricSecurityKey(key)
            };

            options.Events = new JwtBearerEvents
            {
                OnAuthenticationFailed = context =>
                {
                    var logger = context.HttpContext.RequestServices
                        .GetRequiredService<ILogger<JwtTokenService>>();
                    logger.LogWarning(
                        context.Exception,
                        "JWT authentication failed: {Message}",
                        context.Exception.Message);
                    return Task.CompletedTask;
                },
                OnTokenValidated = context =>
                {
                    var logger = context.HttpContext.RequestServices
                        .GetRequiredService<ILogger<JwtTokenService>>();
                    var userId = context.Principal?.FindFirst(System.Security.Claims.ClaimTypes.NameIdentifier)?.Value;
                    logger.LogDebug("JWT token validated successfully for user: {UserId}", userId);
                    return Task.CompletedTask;
                },
                OnChallenge = context =>
                {
                    var logger = context.HttpContext.RequestServices
                        .GetRequiredService<ILogger<JwtTokenService>>();
                    logger.LogWarning(
                        "JWT authentication challenge: {Error} - {ErrorDescription}",
                        context.Error,
                        context.ErrorDescription);
                    return Task.CompletedTask;
                }
            };
        });

        return services;
    }

    private static IServiceCollection AddRepositories(this IServiceCollection services)
    {
        services.AddScoped<IProductRepository, ProductRepository>();
        services.AddScoped<IUserRepository, UserRepository>();
        services.AddScoped<IRoleRepository, RoleRepository>();
        services.AddScoped<IPermissionRepository, PermissionRepository>();
        services.AddScoped<IRolePermissionRepository, RolePermissionRepository>();
        services.AddScoped<IUserPermissionRepository, UserPermissionRepository>();
        services.AddScoped<IUserRoleRepository, UserRoleRepository>();
        services.AddScoped<IPasswordResetTokenRepository, PasswordResetTokenRepository>();
        services.AddScoped<IEmailConfirmationTokenRepository, EmailConfirmationTokenRepository>();
        services.AddScoped<IUnitOfWork, UnitOfWork>();
        services.AddScoped<IPaymentRepository, PaymentRepository>();

        return services;
    }

    private static IServiceCollection AddInfrastructureServices(this IServiceCollection services)
    {
        services.AddScoped<ICurrentUser, HttpContextCurrentUser>();
        services.AddSingleton(TimeProvider.System);
        services.AddScoped<ITimeProvider, SystemTimeProvider>();
        services.AddScoped<IDocumentStorageService, LocalFileDocumentStorageService>();
        services.AddSingleton<IFeatureFlags, ConfigurationFeatureFlags>();

        return services;
    }

    /// <summary>
    /// Registers bureau-score related services: <see cref="IBureauService"/>
    /// selected via <c>Bureau:Provider</c> in configuration (today only
    /// <c>"Mock"</c> is wired) and the per-borrower
    /// <see cref="IBureauCheckLock"/> that serialises concurrent refreshes
    /// so a single paid provider call is made per burst of requests.
    /// </summary>
    internal static IServiceCollection AddBureauServices(
        this IServiceCollection services,
        IConfiguration configuration)
    {
        services.Configure<BureauOptions>(configuration.GetSection(BureauOptions.SectionName));

        // Provider selection — today only "Mock" is wired. When a real
        // provider is added, branch here on options.Provider and register
        // the corresponding implementation. An unrecognised value is
        // surfaced as a startup-time warning via ILogger so misconfiguration
        // cannot silently fall back to the mock in production.
        var provider = configuration.GetSection(BureauOptions.SectionName)["Provider"] ?? "Mock";
        if (!string.Equals(provider, "Mock", StringComparison.OrdinalIgnoreCase))
        {
            services.AddSingleton<IHostedService>(sp =>
                new UnknownBureauProviderWarning(
                    sp.GetRequiredService<ILoggerFactory>(),
                    provider));
        }

        services.AddScoped<IBureauService, MockBureauService>();

        // Singleton: the per-borrower semaphores MUST outlive any single
        // handler scope so two concurrent scoped handlers see the same gate.
        services.AddSingleton<IBureauCheckLock, InMemoryBureauCheckLock>();

        return services;
    }

    /// <summary>
    /// Startup-time hosted service that emits a single warning when the
    /// configured bureau provider is not recognised. Keeps the fallback to
    /// <see cref="MockBureauService"/> observable rather than silent.
    /// </summary>
    private sealed class UnknownBureauProviderWarning : IHostedService
    {
        private readonly ILogger _logger;
        private readonly string _configuredProvider;

        public UnknownBureauProviderWarning(ILoggerFactory loggerFactory, string configuredProvider)
        {
            _logger = loggerFactory.CreateLogger("VelocityCredit.Infrastructure.Bureau");
            _configuredProvider = configuredProvider;
        }

        public Task StartAsync(CancellationToken cancellationToken)
        {
            _logger.LogWarning(
                "Bureau:Provider is set to '{ConfiguredProvider}', which is not a recognised provider. " +
                "Falling back to the deterministic mock; configure a supported provider for production use.",
                _configuredProvider);
            return Task.CompletedTask;
        }

        public Task StopAsync(CancellationToken cancellationToken) => Task.CompletedTask;
    }

    /// <summary>
    /// Registers Phase 3 services: Razorpay, notifications, parsers, analytics, and background jobs.
    /// Background jobs are only registered when <paramref name="enableBackgroundJobs"/> is <c>true</c>.
    /// </summary>
    internal static IServiceCollection AddPhase3Services(
        this IServiceCollection services,
        IConfiguration configuration,
        IHostEnvironment environment,
        bool enableBackgroundJobs = true)
    {
        // Razorpay (delegated to AddRazorpayPlatform — Phase 02 §17.4).
        services.AddRazorpayPlatform(configuration);

        // Notification sender
        if (environment.IsDevelopment())
            services.AddScoped<INotificationSender, LoggingNotificationSender>();
        else
            services.AddScoped<INotificationSender, LoggingNotificationSender>(); // TODO: SendGrid in prod

        // Parsers & Analytics
        services.AddScoped<ITransactionParser, CsvTransactionParser>();
        services.AddScoped<TransactionParserResolver>();
        services.AddSingleton<TransactionCategorizationEngine>();
        services.AddScoped<RecurrenceDetector>();

        if (enableBackgroundJobs)
        {
            services.Configure<BackgroundJobOptions>(configuration.GetSection(BackgroundJobOptions.SectionName));
            services.AddHostedService<EmiStatusUpdateJob>();
            services.AddHostedService<StalePaymentCleanupJob>();
            services.AddHostedService<NotificationProcessorJob>();
            services.AddHostedService<EmiReminderJob>();
            services.AddHostedService<DisbursementPollingJob>();
            services.AddHostedService<BalanceSnapshotJob>();
            services.AddHostedService<RefundReconcileJob>();
            services.AddHostedService<MandateStuckJob>();
        }

        return services;
    }

    private static IServiceCollection AddPhase3HealthChecks(this IServiceCollection services)
    {
        // The Razorpay health check is owned by AddRazorpayPlatform (Phase 04 §30.4)
        // — registering it here too produced two checks named "razorpay" which doubled
        // outbound API probes per /health hit and produced ambiguous reporting.
        // The unified registration uses tags ["razorpay","ready","external","payment"]
        // so both /health/razorpay and the older [external|payment] filters keep working.
        services.AddHealthChecks()
            .AddCheck<NotificationQueueHealthCheck>("notification-queue", tags: ["internal", "notification"])
            .AddCheck<StalePaymentHealthCheck>("stale-payments", tags: ["internal", "payment"]);

        return services;
    }

    private static IServiceCollection AddPhase3Metrics(this IServiceCollection services)
    {
        services.AddSingleton<PaymentMetrics>();
        services.AddSingleton<AnalyticsMetrics>();
        services.AddSingleton<NotificationMetrics>();

        return services;
    }

    /// <summary>
    /// Registers Phase 4 AI services: ONNX inference engines, feature mappers, chatbot,
    /// transaction categorization, cross-cutting concerns (security, telemetry, warmup).
    /// </summary>
    internal static IServiceCollection AddPhase4AiServices(
        this IServiceCollection services,
        IConfiguration configuration)
    {
        // Configuration
        services.Configure<AiOptions>(configuration.GetSection(AiOptions.SectionName));

        // Security — Model integrity verification + debounced cache in front
        // of it (shared between /health/ai, /api/v1/ai/status, and warmup).
        services.AddSingleton<ModelIntegrityVerifier>();
        services.AddSingleton<ModelIntegrityCache>();

        // Feature Vector Sanitizer — Singleton (stateless)
        services.AddSingleton<FeatureVectorSanitizer>();

        // Feature Mappers — Singleton (stateless)
        services.AddSingleton<CreditScoringFeatureMapper>();
        services.AddSingleton<LoanRecommendationFeatureMapper>();
        services.AddSingleton<AnomalyDetectionFeatureMapper>();
        services.AddSingleton<FinancialHealthFeatureMapper>();

        // ONNX Services — Singleton (InferenceSession is thread-safe)
        services.AddSingleton<ICreditScoringService, OnnxCreditScoringService>();
        services.AddSingleton<ILoanRecommendationService, OnnxLoanRecommendationService>();
        services.AddSingleton<IAnomalyDetectionService, OnnxAnomalyDetectionService>();
        services.AddSingleton<IFinancialHealthService, OnnxFinancialHealthService>();

        // Layer-pure projection of CreditScoringOptions for Application handlers
        // (e.g. GetCreditScoreQueryHandler reads CibilBlendWeight). See Issue #3.
        services.AddSingleton<ICreditScoringOptionsView, CreditScoringOptionsView>();

        // Derived risk-factor / improvement-suggestion narrative (GAP_03 §2.5).
        services.AddSingleton<IRiskFactorDeriver, RiskFactorDeriver>();

        // Chatbot — Scoped: factory depends on scoped repositories + ICurrentUser
        // so it must share the request lifetime.
        services.AddScoped<ChatbotKernelFactory>();
        services.AddScoped<IChatbotService, SemanticKernelChatbotService>();

        // GPT Transaction Categorization — Scoped (reads options + uses HttpClient per request).
        // Falls back to TransactionCategorizationEngine (keyword-based) when API key is missing or call fails.
        services.AddHttpClient("OpenAI", client =>
        {
            client.BaseAddress = new Uri("https://api.openai.com/");
            client.DefaultRequestHeaders.Add("Accept", "application/json");
        });
        services.AddScoped<ITransactionCategorizationAiService, OpenAiTransactionCategorizationService>();


        // Telemetry — AI-specific metrics
        services.AddSingleton<AiMetrics>();

        // Warmup — Pre-warms ONNX sessions and verifies model integrity at startup.
        // Disabled via AI:EnableWarmup = false for hosts that don't serve AI endpoints.
        var enableWarmup = configuration.GetValue<bool?>($"{AiOptions.SectionName}:EnableWarmup") ?? true;
        if (enableWarmup)
        {
            services.AddHostedService<AiModelWarmupService>();
        }

        return services;
    }

    private static IServiceCollection AddPhase4HealthChecks(this IServiceCollection services)
    {
        services.AddHealthChecks()
            .AddCheck<AiModelHealthCheck>("ai-models", tags: ["internal", "ai"])
            // End-to-end AI readiness — ONNX integrity + OpenAI key + Semantic Kernel build.
            // Surfaced under /health/ai in API hosts (see Api/Program.cs + AdminApi/Program.cs).
            .AddCheck<AiReadinessHealthCheck>("ai-readiness", tags: ["ai", "ai-readiness"]);

        return services;
    }
}
