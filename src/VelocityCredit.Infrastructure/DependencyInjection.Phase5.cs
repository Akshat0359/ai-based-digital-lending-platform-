using VelocityCredit.Application.Abstractions;
using VelocityCredit.Infrastructure.HealthChecks;
using VelocityCredit.Infrastructure.Options;
using VelocityCredit.Infrastructure.Services;
using VelocityCredit.Infrastructure.Telemetry;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace VelocityCredit.Infrastructure;

/// <summary>
/// Phase 5 Admin service registrations: reconciliation, dashboard aggregation,
/// settlement service, health checks, metrics, and background jobs.
/// </summary>
public static partial class DependencyInjection
{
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
        // Phase 04 §28 — disputes reconciliation lane chargeback source.
        services.AddScoped<Services.Razorpay.IRazorpayChargebackSource, Services.Razorpay.StubRazorpayChargebackSource>();

        // Dashboard aggregation
        services.AddScoped<IDashboardAggregationService, DashboardAggregationService>();
        services.AddMemoryCache();
        services.AddSingleton<IDashboardCache, MemoryDashboardCache>();

        // Background jobs — only registered when enableBackgroundJobs is true.
        // The host intended to execute these admin-specific jobs should set enableBackgroundJobs = true.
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
