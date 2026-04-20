using Microsoft.Extensions.Configuration;
using VelocityCredit.Application.Abstractions;

namespace VelocityCredit.Infrastructure.Services;

/// <summary>
/// Default <see cref="IFeatureFlags"/> implementation — reads boolean flags
/// from the <c>Features</c> section of application configuration, e.g.
/// <c>Features:AutoBureauCheckOnStatement = true</c>.
/// </summary>
public sealed class ConfigurationFeatureFlags : IFeatureFlags
{
    private const string SectionName = "Features";

    private readonly IConfiguration _configuration;

    public ConfigurationFeatureFlags(IConfiguration configuration)
    {
        _configuration = configuration;
    }

    public bool IsEnabled(string name, bool defaultValue = false)
    {
        if (string.IsNullOrWhiteSpace(name))
            return defaultValue;

        var raw = _configuration[$"{SectionName}:{name}"];
        if (string.IsNullOrWhiteSpace(raw))
            return defaultValue;

        return bool.TryParse(raw, out var parsed) ? parsed : defaultValue;
    }
}
