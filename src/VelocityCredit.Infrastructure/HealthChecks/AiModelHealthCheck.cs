using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Diagnostics.HealthChecks;
using Microsoft.Extensions.Logging;
using VelocityCredit.Application.Abstractions.AI;

namespace VelocityCredit.Infrastructure.HealthChecks;

/// <summary>
/// Health check that verifies all ONNX AI model services are registered and resolvable.
/// Reports Healthy when all four services resolve, Degraded when some fail, and Unhealthy when all fail.
/// </summary>
public sealed class AiModelHealthCheck : IHealthCheck
{
    private readonly IServiceProvider _serviceProvider;
    private readonly ILogger<AiModelHealthCheck> _logger;

    public AiModelHealthCheck(
        IServiceProvider serviceProvider,
        ILogger<AiModelHealthCheck> logger)
    {
        _serviceProvider = serviceProvider;
        _logger = logger;
    }

    public Task<HealthCheckResult> CheckHealthAsync(
        HealthCheckContext context,
        CancellationToken cancellationToken = default)
    {
        var resolved = new List<string>();
        var failed = new List<string>();

        TryResolve<ICreditScoringService>("CreditScoring", resolved, failed);
        TryResolve<ILoanRecommendationService>("LoanRecommendation", resolved, failed);
        TryResolve<IAnomalyDetectionService>("AnomalyDetection", resolved, failed);
        TryResolve<IFinancialHealthService>("FinancialHealth", resolved, failed);

        var data = new Dictionary<string, object>
        {
            ["resolvedServices"] = string.Join(", ", resolved),
            ["failedServices"] = string.Join(", ", failed)
        };

        if (failed.Count == 0)
        {
            return Task.FromResult(HealthCheckResult.Healthy(
                "All AI model services are available.",
                data));
        }

        if (resolved.Count == 0)
        {
            return Task.FromResult(HealthCheckResult.Unhealthy(
                $"All AI model services are unavailable: {string.Join(", ", failed)}.",
                data: data));
        }

        return Task.FromResult(HealthCheckResult.Degraded(
            $"Some AI model services are unavailable: {string.Join(", ", failed)}.",
            data: data));
    }

    private void TryResolve<T>(string modelName, List<string> resolved, List<string> failed)
        where T : class
    {
        try
        {
            var service = _serviceProvider.GetService<T>();

            if (service is not null)
            {
                resolved.Add(modelName);
            }
            else
            {
                _logger.LogWarning("AI model service {ModelName} is not registered", modelName);
                failed.Add(modelName);
            }
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Failed to resolve AI model service {ModelName}", modelName);
            failed.Add(modelName);
        }
    }
}
