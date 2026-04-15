using System.Text;
using VelocityCredit.Application.Abstractions;
using VelocityCredit.Application.Abstractions.Authentication;
using VelocityCredit.Application.Abstractions.Repositories;
using VelocityCredit.Application.Abstractions.Repositories.Lending;
using VelocityCredit.Application.Analytics;
using VelocityCredit.Domain.ValueObjects;
using VelocityCredit.Infrastructure.Authentication;
using VelocityCredit.Infrastructure.Jobs;
using VelocityCredit.Infrastructure.Options;
using VelocityCredit.Infrastructure.Parsers;
using VelocityCredit.Infrastructure.Persistence;
using VelocityCredit.Infrastructure.Repositories;
using VelocityCredit.Infrastructure.Services;
using VelocityCredit.Infrastructure.Storage;
using VelocityCredit.Infrastructure.Time;

using VelocityCredit.Application.Abstractions.AI;
using VelocityCredit.Infrastructure.AI.Chatbot;
using VelocityCredit.Infrastructure.AI.Mappers;
using VelocityCredit.Infrastructure.AI.Security;
using VelocityCredit.Infrastructure.AI.Services;
using VelocityCredit.Infrastructure.HealthChecks;
using VelocityCredit.Infrastructure.Telemetry;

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
public static class DependencyInjection
{
    /// <summary>
    /// Adds all Infrastructure layer services to the dependency injection container.
    /// </summary>
    /// <param name="services">The service collection.</param>
    /// <param name="configuration">The application configuration.</param>
    /// <param name="environment">The hosting environment.</param>
    /// <param name="enableBackgroundJobs">
    /// When <c>true</c> (default), background hosted services are registered.
    /// Pass <c>false</c> for hosts that should not run background jobs
    /// (e.g., AdminApi) to avoid duplicate processing.
    /// </param>
    /// <returns>The service collection for chaining.</returns>
    public static IServiceCollection AddInfrastructure(
        this IServiceCollection services,
        IConfiguration configuration,
        IHostEnvironment environment,
        bool enableBackgroundJobs = true)
    {
        // Add database context
        services.AddDatabase(configuration);

        // Add authentication services
        services.AddAuthenticationServices(configuration, environment);

        // Add repositories
        services.AddRepositories();

        // Add other infrastructure services
        services.AddInfrastructureServices();

        // Add Phase 3 services
        services.AddPhase3Services(configuration, environment, enableBackgroundJobs);

        // Add Phase 4 AI services
        services.AddPhase4AiServices(configuration);

        // Add Phase 5 Admin services
        services.AddPhase5AdminServices(configuration, enableBackgroundJobs);

        // Add health checks
        services.AddPhase3HealthChecks();
        services.AddPhase4HealthChecks();
        services.AddPhase5HealthChecks();

        // Add OpenTelemetry metrics
        services.AddPhase3Metrics();
        services.AddPhase5Metrics();

        return services;
    }

    /// <summary>
    /// Configures the database context with SQL Server.
    /// </summary>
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

    /// <summary>
    /// Configures JWT authentication services.
    /// </summary>
    private static IServiceCollection AddAuthenticationServices(
        this IServiceCollection services,
        IConfiguration configuration,
        IHostEnvironment environment)
    {
        // Register authentication services
        services.AddScoped<IPasswordHasher, PasswordHasher>();
        services.AddScoped<IJwtTokenService, JwtTokenService>();
        services.AddScoped<IAuthenticationService, AuthenticationService>();

        // Register password validator
        services.AddScoped<IPasswordValidator, PasswordValidator>();

        // Configure JWT options
        services.Configure<JwtOptions>(configuration.GetSection(JwtOptions.SectionName));

        // Configure password policy options
        services.Configure<PasswordPolicyOptions>(options =>
        {
            configuration.GetSection(PasswordPolicyOptions.SectionName).Bind(options);
            options.Validate();
        });

        // Validate JWT options on startup
        var jwtOptions = configuration
            .GetSection(JwtOptions.SectionName)
            .Get<JwtOptions>() ?? throw new InvalidOperationException("JWT configuration is missing");

        jwtOptions.Validate();

        // Configure JWT Authentication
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
            options.RequireHttpsMetadata = !environment.IsDevelopment(); // Allow HTTP in development

            options.TokenValidationParameters = new TokenValidationParameters
            {
                ValidateIssuer = true,
                ValidateAudience = true,
                ValidateLifetime = true,
                ValidateIssuerSigningKey = true,
                ClockSkew = TimeSpan.FromMinutes(5), // Allow 5-minute tolerance for clock skew

                ValidIssuer = jwtOptions.Issuer,
                ValidAudience = jwtOptions.Audience,
                IssuerSigningKey = new SymmetricSecurityKey(key)
            };

            // Configure event handlers for better logging and debugging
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

    /// <summary>
    /// Registers repository implementations.
    /// </summary>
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

        return services;
    }

    /// <summary>
    /// Registers other infrastructure services.
    /// </summary>
    private static IServiceCollection AddInfrastructureServices(this IServiceCollection services)
    {
        services.AddScoped<ICurrentUser, HttpContextCurrentUser>();
        services.AddSingleton(TimeProvider.System);
        services.AddScoped<ITimeProvider, SystemTimeProvider>();

        // Document storage — LocalFile for dev; swap to AzureBlobDocumentStorageService in prod
        services.AddScoped<IDocumentStorageService, LocalFileDocumentStorageService>();

        return services;
    }

    /// <summary>
    /// Registers Phase 3 services: Razorpay, notifications, parsers, analytics, and background jobs.
    /// Background jobs are only registered when <paramref name="enableBackgroundJobs"/> is <c>true</c>
    /// (default). Set to <c>false</c> in hosts that should not run background processing
    /// (e.g., AdminApi) to prevent duplicate job execution across multiple processes.
    /// </summary>
    internal static IServiceCollection AddPhase3Services(
        this IServiceCollection services,
        IConfiguration configuration,
        IHostEnvironment environment,
        bool enableBackgroundJobs = true)
    {
        // Razorpay
        services.Configure<RazorpayOptions>(configuration.GetSection(RazorpayOptions.SectionName));
        services.AddHttpClient("Razorpay", (sp, client) =>
        {
            var options = sp.GetRequiredService<IOptions<RazorpayOptions>>().Value;
            client.BaseAddress = new Uri(options.BaseUrl);
            var credentials = Convert.ToBase64String(
                Encoding.UTF8.GetBytes($"{options.KeyId}:{options.KeySecret}"));
            client.DefaultRequestHeaders.Authorization =
                new System.Net.Http.Headers.AuthenticationHeaderValue("Basic", credentials);
        });
        services.AddScoped<IRazorpayService, RazorpayService>();

        // Notification sender (dev mode)
        if (environment.IsDevelopment())
            services.AddScoped<INotificationSender, LoggingNotificationSender>();
        else
            services.AddScoped<INotificationSender, LoggingNotificationSender>(); // TODO: Use SendGridNotificationSender in prod

        // Parsers & Analytics
        services.AddScoped<ITransactionParser, CsvTransactionParser>();
        services.AddScoped<TransactionParserResolver>();
        services.AddSingleton<TransactionCategorizationEngine>();
        services.AddScoped<RecurrenceDetector>();

        // Background jobs — only registered when enableBackgroundJobs is true.
        // This prevents duplicate processing when multiple hosts share the same database.
        if (enableBackgroundJobs)
        {
            services.Configure<BackgroundJobOptions>(configuration.GetSection(BackgroundJobOptions.SectionName));
            services.AddHostedService<EmiStatusUpdateJob>();
            services.AddHostedService<StalePaymentCleanupJob>();
            services.AddHostedService<NotificationProcessorJob>();
            services.AddHostedService<EmiReminderJob>();
            services.AddHostedService<DisbursementPollingJob>();
        }

        return services;
    }

    /// <summary>
    /// Registers Phase 3 health checks for Razorpay, notification queue, and stale payments.
    /// </summary>
    private static IServiceCollection AddPhase3HealthChecks(this IServiceCollection services)
    {
        services.AddHealthChecks()
            .AddCheck<RazorpayHealthCheck>("razorpay", tags: ["external", "payment"])
            .AddCheck<NotificationQueueHealthCheck>("notification-queue", tags: ["internal", "notification"])
            .AddCheck<StalePaymentHealthCheck>("stale-payments", tags: ["internal", "payment"]);

        return services;
    }

    /// <summary>
    /// Registers OpenTelemetry metrics instrumentation for payments, analytics, and notifications.
    /// </summary>
    private static IServiceCollection AddPhase3Metrics(this IServiceCollection services)
    {
        services.AddSingleton<PaymentMetrics>();
        services.AddSingleton<AnalyticsMetrics>();
        services.AddSingleton<NotificationMetrics>();

        return services;
    }

    /// <summary>
    /// Registers Phase 4 AI services: ONNX inference engines, feature mappers, chatbot,
    /// cross-cutting concerns (security, telemetry, warmup, health checks).
    /// </summary>
    internal static IServiceCollection AddPhase4AiServices(
        this IServiceCollection services,
        IConfiguration configuration)
    {
        // Configuration
        services.Configure<AiOptions>(configuration.GetSection(AiOptions.SectionName));

        // Security — Model integrity verification
        services.AddSingleton<ModelIntegrityVerifier>();

        // Feature Vector Sanitizer — Singleton (stateless)
        services.AddSingleton<FeatureVectorSanitizer>();

        // Feature Mappers — Singleton (stateless)
        services.AddSingleton<CreditScoringFeatureMapper>();
        services.AddSingleton<LoanRecommendationFeatureMapper>();
        services.AddSingleton<AnomalyDetectionFeatureMapper>();
        services.AddSingleton<FinancialHealthFeatureMapper>();

        // ONNX Services — Singleton (InferenceSession thread-safe)
        services.AddSingleton<ICreditScoringService, OnnxCreditScoringService>();
        services.AddSingleton<ILoanRecommendationService, OnnxLoanRecommendationService>();
        services.AddSingleton<IAnomalyDetectionService, OnnxAnomalyDetectionService>();
        services.AddSingleton<IFinancialHealthService, OnnxFinancialHealthService>();

        // Chatbot — Scoped (per-request conversation context)
        services.AddSingleton<ChatbotKernelFactory>();
        services.AddScoped<IChatbotService, SemanticKernelChatbotService>();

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

    /// <summary>
    /// Registers Phase 4 AI model health checks.
    /// </summary>
    private static IServiceCollection AddPhase4HealthChecks(this IServiceCollection services)
    {
        services.AddHealthChecks()
            .AddCheck<AiModelHealthCheck>("ai-models", tags: ["internal", "ai"]);

        return services;
    }

    /// <summary>
    /// Registers Phase 5 Admin services: state snapshot, correlation ID, reconciliation engine,
    /// dashboard aggregation, and settlement service.
    /// </summary>
    internal static IServiceCollection AddPhase5AdminServices(
        this IServiceCollection services,
        IConfiguration configuration,
        bool enableBackgroundJobs = true)
    {
        // Core admin services
        services.AddScoped<IStateSnapshotService, StateSnapshotService>();
        services.AddScoped<ICorrelationIdProvider, CorrelationIdProvider>();

        // Reconciliation
        services.Configure<ReconciliationOptions>(
            configuration.GetSection(ReconciliationOptions.SectionName));
        services.AddScoped<IReconciliationEngine, ReconciliationEngine>();
        services.AddScoped<IRazorpaySettlementService, RazorpaySettlementService>();

        // Dashboard aggregation
        services.AddScoped<IDashboardAggregationService, DashboardAggregationService>();

        // Background jobs — only registered when enableBackgroundJobs is true.
        // AdminApi should set enableBackgroundJobs = true to run admin-specific jobs.
        if (enableBackgroundJobs)
        {
            services.AddHostedService<Jobs.DashboardSnapshotJob>();
            services.AddHostedService<Jobs.ReconciliationJob>();
            services.AddHostedService<Jobs.NpaClassificationJob>();
            services.AddHostedService<Jobs.AdminAlertJob>();
            services.AddHostedService<Jobs.AuditLogArchiveJob>();
        }

        return services;
    }

    /// <summary>
    /// Registers Phase 5 health checks for dashboard snapshot freshness,
    /// audit log table growth, and reconciliation job status.
    /// </summary>
    private static IServiceCollection AddPhase5HealthChecks(this IServiceCollection services)
    {
        services.AddHealthChecks()
            .AddCheck<DashboardSnapshotFreshnessCheck>(
                "dashboard-snapshot", tags: ["internal", "admin"])
            .AddCheck<AuditLogTableGrowthCheck>(
                "audit-log-growth", tags: ["internal", "admin"])
            .AddCheck<ReconciliationJobHealthCheck>(
                "reconciliation-job", tags: ["internal", "admin"]);

        return services;
    }

    /// <summary>
    /// Registers Phase 5 admin OpenTelemetry metrics instrumentation.
    /// </summary>
    private static IServiceCollection AddPhase5Metrics(this IServiceCollection services)
    {
        services.AddSingleton<AdminMetrics>();

        return services;
    }
}

