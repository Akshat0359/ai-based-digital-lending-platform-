using VelocityCredit.ApiClient.Configuration;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Options;

namespace VelocityCredit.AdminWeb.Configuration;

/// <summary>
/// Applies post-configuration logic for <see cref="ApiClientOptions"/> so the regular API client
/// (used for authentication endpoints like login/register/logout) resolves its base URL from
/// Aspire service discovery when running inside the orchestrator.
/// </summary>
public sealed class ApiClientOptionsPostConfigure : IPostConfigureOptions<ApiClientOptions>
{
    private readonly IConfiguration _configuration;

    /// <summary>
    /// Initializes a new instance of the <see cref="ApiClientOptionsPostConfigure"/> class.
    /// </summary>
    /// <param name="configuration">Application configuration used to resolve service discovery overrides.</param>
    public ApiClientOptionsPostConfigure(IConfiguration configuration)
    {
        _configuration = configuration;
    }

    /// <summary>
    /// Ensures the API client base URL falls back to Aspire service discovery values when not provided in configuration.
    /// </summary>
    /// <param name="name">The name of the options instance being configured.</param>
    /// <param name="options">The options instance to configure.</param>
    public void PostConfigure(string? name, ApiClientOptions options)
    {
        if (!string.IsNullOrWhiteSpace(options.BaseUrl))
        {
            return;
        }

        options.BaseUrl =
            _configuration["services:api:https:0"] ??
            _configuration["services:api:http:0"] ??
            "https://localhost:7123";
    }
}
