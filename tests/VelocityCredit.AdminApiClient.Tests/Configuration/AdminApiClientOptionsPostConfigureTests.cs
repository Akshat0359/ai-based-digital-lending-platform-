using FluentAssertions;
using Microsoft.Extensions.Configuration;
using VelocityCredit.AdminApiClient.Configuration;
using Xunit;

namespace VelocityCredit.AdminApiClient.Tests.Configuration;

/// <summary>
/// Tests for AdminApiClientOptionsPostConfigure (AdminWeb-specific PostConfigure is tested here
/// by verifying that the AdminApiClient's development fallback URL matches launchSettings.json).
/// </summary>
public class AdminApiClientOptionsPostConfigureTests
{
    [Fact]
    public void PostConfigure_WhenBaseUrlAlreadySet_ShouldNotOverride()
    {
        var config = new ConfigurationBuilder().Build();
        var postConfigure = new VelocityCredit.AdminWeb.Configuration.AdminApiClientOptionsPostConfigure(config);
        var options = new AdminApiClientOptions { BaseUrl = "https://custom:9999" };

        postConfigure.PostConfigure(null, options);

        options.BaseUrl.Should().Be("https://custom:9999");
    }

    [Fact]
    public void PostConfigure_WhenAspireHttpsAvailable_ShouldUseIt()
    {
        var config = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["services:admin-api:https:0"] = "https://aspire-admin:12345"
            })
            .Build();

        var postConfigure = new VelocityCredit.AdminWeb.Configuration.AdminApiClientOptionsPostConfigure(config);
        var options = new AdminApiClientOptions();

        postConfigure.PostConfigure(null, options);

        options.BaseUrl.Should().Be("https://aspire-admin:12345");
    }

    [Fact]
    public void PostConfigure_WhenAspireHttpAvailable_ShouldUseIt()
    {
        var config = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["services:admin-api:http:0"] = "http://aspire-admin:54321"
            })
            .Build();

        var postConfigure = new VelocityCredit.AdminWeb.Configuration.AdminApiClientOptionsPostConfigure(config);
        var options = new AdminApiClientOptions();

        postConfigure.PostConfigure(null, options);

        options.BaseUrl.Should().Be("http://aspire-admin:54321");
    }

    /// <summary>
    /// When no Aspire service discovery keys are present and no BaseUrl is configured,
    /// the fallback must match the Admin API's launchSettings.json HTTPS URL (7290).
    /// </summary>
    [Fact]
    public void PostConfigure_WhenNoAspireKeys_ShouldFallbackToAdminApiDevPort()
    {
        var config = new ConfigurationBuilder().Build();
        var postConfigure = new VelocityCredit.AdminWeb.Configuration.AdminApiClientOptionsPostConfigure(config);
        var options = new AdminApiClientOptions();

        postConfigure.PostConfigure(null, options);

        options.BaseUrl.Should().Be("https://localhost:7290",
            "fallback must match Admin API's HTTPS development URL from launchSettings.json");
    }
}
