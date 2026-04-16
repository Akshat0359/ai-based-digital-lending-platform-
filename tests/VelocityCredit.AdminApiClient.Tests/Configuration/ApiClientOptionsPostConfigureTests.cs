using FluentAssertions;
using Microsoft.Extensions.Configuration;
using VelocityCredit.ApiClient.Configuration;
using Xunit;

namespace VelocityCredit.AdminApiClient.Tests.Configuration;

/// <summary>
/// Tests for ApiClientOptionsPostConfigure in AdminWeb, ensuring the regular API
/// fallback URL matches the Api project's launchSettings.json HTTPS port (7123).
/// </summary>
public class ApiClientOptionsPostConfigureTests
{
    [Fact]
    public void PostConfigure_WhenBaseUrlAlreadySet_ShouldNotOverride()
    {
        var config = new ConfigurationBuilder().Build();
        var postConfigure = new VelocityCredit.AdminWeb.Configuration.ApiClientOptionsPostConfigure(config);
        var options = new ApiClientOptions { BaseUrl = "https://custom:8888" };

        postConfigure.PostConfigure(null, options);

        options.BaseUrl.Should().Be("https://custom:8888");
    }

    [Fact]
    public void PostConfigure_WhenAspireHttpsAvailable_ShouldUseIt()
    {
        var config = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["services:api:https:0"] = "https://aspire-api:11111"
            })
            .Build();

        var postConfigure = new VelocityCredit.AdminWeb.Configuration.ApiClientOptionsPostConfigure(config);
        var options = new ApiClientOptions();

        postConfigure.PostConfigure(null, options);

        options.BaseUrl.Should().Be("https://aspire-api:11111");
    }

    /// <summary>
    /// When no Aspire service discovery keys are present and no BaseUrl is configured,
    /// the fallback must match the Api project's launchSettings.json HTTPS URL (7123).
    /// </summary>
    [Fact]
    public void PostConfigure_WhenNoAspireKeys_ShouldFallbackToApiDevPort()
    {
        var config = new ConfigurationBuilder().Build();
        var postConfigure = new VelocityCredit.AdminWeb.Configuration.ApiClientOptionsPostConfigure(config);
        var options = new ApiClientOptions();

        postConfigure.PostConfigure(null, options);

        options.BaseUrl.Should().Be("https://localhost:7123",
            "fallback must match Api project's HTTPS development URL from launchSettings.json");
    }
}
