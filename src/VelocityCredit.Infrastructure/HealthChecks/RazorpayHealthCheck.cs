using Microsoft.Extensions.Diagnostics.HealthChecks;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using VelocityCredit.Infrastructure.Options;

namespace VelocityCredit.Infrastructure.HealthChecks;

/// <summary>
/// Health check that verifies connectivity to the Razorpay API.
/// Makes a basic HTTP request to the Razorpay API base URL with authentication.
/// </summary>
public sealed class RazorpayHealthCheck : IHealthCheck
{
    private readonly HttpClient _httpClient;
    private readonly ILogger<RazorpayHealthCheck> _logger;

    public RazorpayHealthCheck(
        IHttpClientFactory httpClientFactory,
        ILogger<RazorpayHealthCheck> logger)
    {
        _httpClient = httpClientFactory.CreateClient("Razorpay");
        _logger = logger;
    }

    public async Task<HealthCheckResult> CheckHealthAsync(
        HealthCheckContext context,
        CancellationToken cancellationToken = default)
    {
        try
        {
            using var response = await _httpClient.GetAsync(
                "payments?count=1",
                cancellationToken);

            if (response.IsSuccessStatusCode)
            {
                return HealthCheckResult.Healthy("Razorpay API is reachable.");
            }

            // 401 means the endpoint is reachable but credentials may be wrong
            // This still counts as "reachable" for a health check
            if (response.StatusCode == System.Net.HttpStatusCode.Unauthorized)
            {
                return HealthCheckResult.Degraded(
                    "Razorpay API is reachable but authentication failed. Check credentials.");
            }

            return HealthCheckResult.Unhealthy(
                $"Razorpay API returned status code {(int)response.StatusCode}.");
        }
        catch (HttpRequestException ex)
        {
            _logger.LogWarning(ex, "Razorpay API health check failed: network error");
            return HealthCheckResult.Unhealthy(
                "Razorpay API is unreachable.", ex);
        }
        catch (TaskCanceledException ex) when (!cancellationToken.IsCancellationRequested)
        {
            _logger.LogWarning(ex, "Razorpay API health check timed out");
            return HealthCheckResult.Unhealthy(
                "Razorpay API health check timed out.", ex);
        }
    }
}
