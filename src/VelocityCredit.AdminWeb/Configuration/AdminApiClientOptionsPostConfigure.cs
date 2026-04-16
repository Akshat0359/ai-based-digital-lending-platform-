using VelocityCredit.AdminApiClient.Configuration;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Options;

namespace VelocityCredit.AdminWeb.Configuration;

/// <summary>
/// Applies post-configuration logic for <see cref="AdminApiClientOptions"/> that depends on dynamic environment data.
/// </summary>
public sealed class AdminApiClientOptionsPostConfigure : IPostConfigureOptions<AdminApiClientOptions>
{
    private readonly IConfiguration _configuration;

    /// <summary>
    /// Initializes a new instance of the <see cref="AdminApiClientOptionsPostConfigure"/> class.
    /// </summary>
    /// <param name="configuration">Application configuration used to resolve service discovery overrides.</param>
    public AdminApiClientOptionsPostConfigure(IConfiguration configuration)
    {
        _configuration = configuration;
    }

    /// <summary>
    /// Ensures the Admin API client base URL falls back to Aspire service discovery values when not provided in configuration.
    /// </summary>
    /// <param name="name">The name of the options instance being configured.</param>
    /// <param name="options">The options instance to configure.</param>
    public void PostConfigure(string? name, AdminApiClientOptions options)
    {
        if (!string.IsNullOrWhiteSpace(options.BaseUrl))
        {
            return;
        }

        options.BaseUrl =
            _configuration["services:admin-api:https:0"] ??
            _configuration["services:admin-api:http:0"] ??
            "https://localhost:7290";
    }
}
